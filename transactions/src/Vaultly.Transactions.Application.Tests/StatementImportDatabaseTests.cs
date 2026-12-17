using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using NUnit.Framework;

using Testcontainers.PostgreSql;

using Vaultly.Core.Amounts;
using Vaultly.Core.Persistence;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Infrastructure.Persistence;
using Vaultly.Transactions.Infrastructure.StatementImports;
using Vaultly.Transactions.Infrastructure.Transactions;

namespace Vaultly.Transactions.Application.Tests;

/// <summary>What only a real Postgres does (Testcontainers, needs Docker): the unique index and migrating existing rows.</summary>
[TestFixture]
public sealed class StatementImportDatabaseTests
{
    private static readonly OwnerId Owner = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly Guid ExistingTransaction = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateOnly Day = new(2026, 11, 20);
    private static readonly CounterpartyAccount Number = CounterpartyAccount.From("11222233334444555566667777")!;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:19-alpine").Build();

    [OneTimeSetUp]
    public async Task StartDatabase_WithATransactionFromBeforeImports()
    {
        await _postgres.StartAsync();
        await using var dbContext = DbContext();
        await dbContext.GetService<IMigrator>().MigrateAsync("AddTransactionCategories");
        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "Transactions" ("Id", "OwnerId", "AccountId", "Amount", "Currency", "BookedOn", "Description", "Category",
                 "CategorySource", "Status", "PostedAmount", "PostedBookedOn", "RecordedAt", "Version")
             VALUES ({ExistingTransaction}, {Owner.Value}, {Guid.NewGuid()}, -5, 'PLN', {Day}, 'Shop', 'other',
                 'automatic', 'posted', -5, {Day}, now(), 1)
             """);
        await dbContext.Database.MigrateAsync();
    }

    [OneTimeTearDown]
    public Task StopDatabase() => _postgres.DisposeAsync().AsTask();

    [Test]
    public async Task ATransactionFromBeforeImports_IsManual()
    {
        await using var dbContext = DbContext();

        var transaction = await dbContext.Transactions.SingleAsync(x => x.Id == new TransactionId(ExistingTransaction));

        Assert.That(transaction.Source, Is.EqualTo(TransactionSource.Manual));
    }

    [Test]
    public async Task AnImport_IsReadBack_WithTheBanksData()
    {
        var account = OpenAccount();
        var import = await ImportAsync(account);

        await using var dbContext = DbContext();
        var transactions = new TransactionRepository(dbContext);
        var ofImport = await transactions.GetOfImportAsync(import.Id, CancellationToken.None);
        var ofNumber = await transactions.GetWithCounterpartyAccountAsync(Owner, Number, CancellationToken.None);
        var readService = new StatementImportReadService(dbContext);
        var existing = await readService.GetTransactionsAsync(account.Id, Owner, Day, Day, CancellationToken.None);
        var imports = await readService.GetImportsAsync(Owner, account.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(ofImport.Single().Title?.Value, Is.EqualTo("Invoice 7"));
            Assert.That(ofNumber.Select(x => x.Id), Does.Contain(ofImport.Single().Id));
            Assert.That(existing.Single().Reference, Is.EqualTo(new BankReference("REF-1")));
            Assert.That(imports.Single().Id, Is.EqualTo(import.Id.Value));
        });
    }

    [Test]
    public async Task TheSameBankTransaction_IsStoredOnce_UntilItsImportIsReverted()
    {
        var account = OpenAccount();
        var import = await ImportAsync(account);

        var twice = Assert.ThrowsAsync<DbUpdateException>(() => ImportAsync(account));
        await RevertAsync(import.Id);

        Assert.That((twice!.InnerException as DbException)?.SqlState, Is.EqualTo("23505"));
        Assert.DoesNotThrowAsync(() => ImportAsync(account));
    }

    private static Account OpenAccount() => Account.Opened(new AccountId(Guid.NewGuid()), Owner, new Currency("PLN"), 1);

    private async Task<StatementImport> ImportAsync(Account account)
    {
        var line = new StatementLine(
            7, Day, Day, -50m, new TransactionDescription("Shop"), TransactionTitle.From("Invoice 7"), Number, new BankReference("REF-1"));
        var (import, transactions) = StatementImport.Start(account, StatementFormat.Ing, [line], DateTimeOffset.UnixEpoch);
        await using var dbContext = DbContext();
        dbContext.StatementImports.Add(import);
        dbContext.Transactions.AddRange(transactions);
        await dbContext.SaveChangesAsync();
        return import;
    }

    private async Task RevertAsync(StatementImportId importId)
    {
        await using var dbContext = DbContext();
        var import = await dbContext.StatementImports.SingleAsync(x => x.Id == importId);
        var transactions = await new TransactionRepository(dbContext).GetOfImportAsync(importId, CancellationToken.None);
        import.ConfirmPosting(import.PendingStepId!.Value, transactions);
        import.Revert(transactions);
        import.ConfirmPosting(import.PendingStepId!.Value, transactions);
        await dbContext.SaveChangesAsync();
    }

    private TransactionsDbContext DbContext()
    {
        var options = new DbContextOptionsBuilder<TransactionsDbContext>();
        options.UsePostgres(_postgres.GetConnectionString());
        return new TransactionsDbContext(options.Options);
    }
}
