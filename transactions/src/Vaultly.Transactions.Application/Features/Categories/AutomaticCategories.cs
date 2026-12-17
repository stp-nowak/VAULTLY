using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Categories;

/// <summary>Finds a transaction's category: the user's decision for its counterparty, then the built-in rules.</summary>
public sealed class AutomaticCategories(ICounterpartyCategoryRepository counterpartyCategories)
{
    public async Task<TransactionCategory> FindAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        var counterparty = transaction.Counterparty ?? Counterparty.Of(transaction.Description);
        var remembered = await counterpartyCategories.GetAsync(transaction.OwnerId, counterparty, cancellationToken);
        return remembered?.Category ?? BuiltInCategoryRules.Match(counterparty, transaction.Amount);
    }
}
