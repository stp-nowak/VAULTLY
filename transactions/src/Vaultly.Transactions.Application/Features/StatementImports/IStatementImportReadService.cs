using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports;

public interface IStatementImportReadService
{
    Task<Account?> GetAccountAsync(AccountId accountId, OwnerId ownerId, CancellationToken cancellationToken);

    /// <summary>The account's transactions of the days, without deleted and rejected ones.</summary>
    Task<IReadOnlyList<ExistingTransaction>> GetTransactionsAsync(
        AccountId accountId, OwnerId ownerId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>The owner's imports that are not reverted, newest first.</summary>
    Task<IReadOnlyList<StatementImportDto>> GetImportsAsync(OwnerId ownerId, AccountId? accountId, CancellationToken cancellationToken);

    Task<StatementImportDto?> GetImportAsync(StatementImportId importId, OwnerId ownerId, CancellationToken cancellationToken);
}
