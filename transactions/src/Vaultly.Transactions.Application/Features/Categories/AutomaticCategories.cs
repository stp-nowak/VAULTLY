using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Categories;

/// <summary>Finds the categories of transactions whose category the user did not choose; see <see cref="CategoryFinder"/>.</summary>
public sealed class AutomaticCategories(ICounterpartyCategoryReadService counterpartyCategories)
{
    public async Task<CategoryFinder> ForOwnerAsync(OwnerId ownerId, CancellationToken cancellationToken)
        => new(await counterpartyCategories.GetOfOwnerAsync(ownerId, cancellationToken));

    public async Task<TransactionCategory> FindAsync(Transaction transaction, CancellationToken cancellationToken)
        => (await ForOwnerAsync(transaction.OwnerId, cancellationToken))
            .Find(transaction.Description, transaction.Title, transaction.CounterpartyAccount, transaction.Amount);
}
