namespace Vaultly.Accounts.Domain.Postings;

public interface IPostingRepository
{
    void Add(Posting posting);

    Task<Posting?> GetAsync(TransactionId transactionId, CancellationToken cancellationToken);

    /// <summary>The postings that exist for the given transactions.</summary>
    Task<IReadOnlyList<Posting>> GetAsync(IReadOnlyCollection<TransactionId> transactionIds, CancellationToken cancellationToken);
}
