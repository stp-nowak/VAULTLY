using Vaultly.Core;

namespace Vaultly.Transactions.Domain.Transactions;

/// <summary>The number the bank gave the transaction, unique within an account.</summary>
public sealed record BankReference
{
    public const int MaxLength = 64;

    public BankReference(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength)
        {
            throw new InvalidValueException($"A bank reference has 1 to {MaxLength} characters.");
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;
}
