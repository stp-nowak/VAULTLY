using Microsoft.EntityFrameworkCore;

using Vaultly.Transactions.Application.Features.StatementImports;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Infrastructure.Persistence;

namespace Vaultly.Transactions.Infrastructure.StatementImports;

public sealed class StatementImportReadService(TransactionsDbContext dbContext) : IStatementImportReadService
{
    public Task<Account?> GetAccountAsync(AccountId accountId, OwnerId ownerId, CancellationToken cancellationToken)
        => dbContext.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId && x.OwnerId == ownerId, cancellationToken);

    public async Task<IReadOnlyList<ExistingTransaction>> GetTransactionsAsync(
        AccountId accountId, OwnerId ownerId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => await dbContext.Transactions.AsNoTracking()
            .Where(x => x.AccountId == accountId && x.OwnerId == ownerId && x.BookedOn >= from && x.BookedOn <= to)
            .Where(x => x.Status != TransactionStatus.Deleted && x.Status != TransactionStatus.Rejected)
            .Select(x => new ExistingTransaction(x.BookedOn, x.Amount, x.BankReference))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StatementImportDto>> GetImportsAsync(
        OwnerId ownerId, AccountId? accountId, CancellationToken cancellationToken)
    {
        var query = OwnedBy(ownerId).Where(x => x.Status != StatementImportStatus.Reverted);
        if (accountId is { } account)
        {
            query = query.Where(x => x.AccountId == account);
        }

        var imports = await query.OrderByDescending(x => x.ImportedAt).ToListAsync(cancellationToken);
        return [.. imports.Select(ToDto)];
    }

    public async Task<StatementImportDto?> GetImportAsync(StatementImportId importId, OwnerId ownerId, CancellationToken cancellationToken)
    {
        var import = await OwnedBy(ownerId).SingleOrDefaultAsync(x => x.Id == importId, cancellationToken);
        return import is null ? null : ToDto(import);
    }

    private IQueryable<StatementImport> OwnedBy(OwnerId ownerId)
        => dbContext.StatementImports.AsNoTracking().Where(x => x.OwnerId == ownerId);

    private static StatementImportDto ToDto(StatementImport import)
        => new(
            import.Id.Value,
            import.AccountId.Value,
            import.Format,
            import.From,
            import.To,
            import.TransactionCount,
            import.Status,
            import.DeclineReason,
            import.ImportedAt);
}
