using Vaultly.Core;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.Categories;

/// <summary>The category a user decided every transaction with a counterparty gets; goes before the built-in rules.</summary>
public sealed class CounterpartyCategory : AggregateRoot
{
    private CounterpartyCategory()
    {
    }

    public OwnerId OwnerId { get; private set; }

    public Counterparty Counterparty { get; private set; } = null!;

    public TransactionCategory Category { get; private set; }

    public static CounterpartyCategory Remember(OwnerId ownerId, Counterparty counterparty, TransactionCategory category)
        => new() { OwnerId = ownerId, Counterparty = counterparty, Category = category };

    public void Change(TransactionCategory category) => Category = category;
}
