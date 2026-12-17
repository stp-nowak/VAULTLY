using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.Categories;

/// <summary>
/// Who a transaction was with, as a key that stays the same between visits: the description in lower case without
/// accents, punctuation and words with digits (shop and terminal numbers), e.g. <c>ŻABKA Z1234</c> → <c>zabka</c>.
/// </summary>
public sealed record Counterparty
{
    public const int MaxLength = TransactionDescription.MaxLength;

    private Counterparty(string value) => Value = value;

    public string Value { get; }

    public static Counterparty Of(TransactionDescription description)
    {
        var words = SimplifiedText.Of(description.Value).Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = words.Where(word => !word.Any(char.IsDigit)).ToArray();
        var key = string.Join(' ', named.Length > 0 ? named : words);
        return new Counterparty(key.Length > 0 ? key : description.Value);
    }

    /// <summary>The key under which a decision is remembered for the other side's account number.</summary>
    public static Counterparty Of(CounterpartyAccount account) => new(account.Value);

    public static Counterparty FromKey(string key) => new(key);

    public override string ToString() => Value;
}
