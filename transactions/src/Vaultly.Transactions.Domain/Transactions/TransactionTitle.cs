namespace Vaultly.Transactions.Domain.Transactions;

/// <summary>The title a bank gave the transaction, e.g. of a transfer.</summary>
public sealed record TransactionTitle
{
    public const int MaxLength = 300;

    private TransactionTitle(string value) => Value = value;

    public string Value { get; }

    /// <summary>The title cut to <see cref="MaxLength"/>, or <c>null</c> when <paramref name="value"/> is blank.</summary>
    public static TransactionTitle? From(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : new TransactionTitle(trimmed.Length > MaxLength ? trimmed[..MaxLength] : trimmed);
    }

    public override string ToString() => Value;
}
