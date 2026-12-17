using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.Categories;

public interface ICounterpartyCategoryRepository
{
    void Add(CounterpartyCategory counterpartyCategory);

    Task<CounterpartyCategory?> GetAsync(OwnerId ownerId, Counterparty counterparty, CancellationToken cancellationToken);
}
