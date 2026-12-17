using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Categories;

/// <summary>
/// Finds categories for one user: their decision for the counterparty's name, then for its account number, then the
/// built-in rules.
/// </summary>
public sealed class CategoryFinder(IReadOnlyDictionary<Counterparty, TransactionCategory> decisions)
{
    public TransactionCategory Find(
        TransactionDescription description, TransactionTitle? title, CounterpartyAccount? account, decimal amount)
    {
        if (decisions.TryGetValue(Counterparty.Of(description), out var byName))
        {
            return byName;
        }

        return account is not null && decisions.TryGetValue(Counterparty.Of(account), out var byAccount)
            ? byAccount
            : BuiltInCategoryRules.Match(description, title, amount);
    }
}
