using Microsoft.EntityFrameworkCore;

using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Infrastructure.Persistence;

namespace Vaultly.Transactions.Infrastructure.Categories;

public sealed class CounterpartyCategoryRepository(TransactionsDbContext dbContext) : ICounterpartyCategoryRepository
{
    public void Add(CounterpartyCategory counterpartyCategory) => dbContext.CounterpartyCategories.Add(counterpartyCategory);

    public Task<CounterpartyCategory?> GetAsync(OwnerId ownerId, Counterparty counterparty, CancellationToken cancellationToken)
        => dbContext.CounterpartyCategories.SingleOrDefaultAsync(
            x => x.OwnerId == ownerId && x.Counterparty == counterparty, cancellationToken);
}
