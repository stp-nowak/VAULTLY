using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.StatementImports;

namespace Vaultly.Transactions.Domain.Transactions;

public interface ITransactionRepository
{
    void Add(Transaction transaction);

    void AddRange(IEnumerable<Transaction> transactions);

    /// <summary>The transaction, or <c>null</c> when it does not exist, is deleted or belongs to another owner.</summary>
    Task<Transaction?> GetAsync(TransactionId transactionId, OwnerId ownerId, CancellationToken cancellationToken);

    /// <summary>The transaction whoever owns it, for answers from Accounts; <c>null</c> when unknown.</summary>
    Task<Transaction?> GetAsync(TransactionId transactionId, CancellationToken cancellationToken);

    /// <summary>The owner's transactions with the counterparty that are not deleted.</summary>
    Task<IReadOnlyList<Transaction>> GetWithCounterpartyAsync(OwnerId ownerId, Counterparty counterparty, CancellationToken cancellationToken);

    /// <summary>The owner's transactions with the other side's account number that are not deleted.</summary>
    Task<IReadOnlyList<Transaction>> GetWithCounterpartyAccountAsync(
        OwnerId ownerId, CounterpartyAccount account, CancellationToken cancellationToken);

    /// <summary>The import's transactions that are not deleted.</summary>
    Task<IReadOnlyList<Transaction>> GetOfImportAsync(StatementImportId importId, CancellationToken cancellationToken);

    /// <summary>Up to <paramref name="limit"/> of everyone's transactions recorded before categories that have none yet.</summary>
    Task<IReadOnlyList<Transaction>> GetUncategorizedAsync(int limit, CancellationToken cancellationToken);
}
