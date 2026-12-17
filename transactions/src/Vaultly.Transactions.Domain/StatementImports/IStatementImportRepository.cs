using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.StatementImports;

public interface IStatementImportRepository
{
    void Add(StatementImport import);

    /// <summary>The import, or <c>null</c> when it does not exist or belongs to another owner.</summary>
    Task<StatementImport?> GetAsync(StatementImportId importId, OwnerId ownerId, CancellationToken cancellationToken);

    /// <summary>The import whoever owns it, for answers from Accounts; <c>null</c> when unknown.</summary>
    Task<StatementImport?> GetAsync(StatementImportId importId, CancellationToken cancellationToken);
}
