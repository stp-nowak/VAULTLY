namespace Vaultly.Transactions.Domain.Transactions;

/// <summary>The bank account number of the other side, digits only.</summary>
public sealed record CounterpartyAccount
{
    /// <summary>Digits of a Polish account number; card and terminal numbers are shorter.</summary>
    public const int Length = 26;

    private CounterpartyAccount(string value) => Value = value;

    public string Value { get; }

    /// <summary>The number, or <c>null</c> when <paramref name="value"/> is not a full account number.</summary>
    public static CounterpartyAccount? From(string? value)
    {
        var digits = string.Concat((value ?? "").Where(char.IsAsciiDigit));
        return digits.Length == Length ? new CounterpartyAccount(digits) : null;
    }

    public override string ToString() => Value;
}
