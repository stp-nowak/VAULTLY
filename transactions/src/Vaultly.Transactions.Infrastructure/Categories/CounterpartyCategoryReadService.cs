using Microsoft.EntityFrameworkCore;

using Vaultly.Transactions.Application.Features.Categories;
using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Infrastructure.Persistence;

namespace Vaultly.Transactions.Infrastructure.Categories;

public sealed class CounterpartyCategoryReadService(TransactionsDbContext dbContext) : ICounterpartyCategoryReadService
{
    public async Task<IReadOnlyDictionary<Counterparty, TransactionCategory>> GetOfOwnerAsync(
        OwnerId ownerId, CancellationToken cancellationToken)
        => await dbContext.CounterpartyCategories.AsNoTracking()
            .Where(x => x.OwnerId == ownerId)
            .ToDictionaryAsync(x => x.Counterparty, x => x.Category, cancellationToken);
}
