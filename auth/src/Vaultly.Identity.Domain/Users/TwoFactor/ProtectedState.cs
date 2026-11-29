using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor;

/// <summary>
/// Encrypted data only a two-factor method's provider can read, such as an authenticator secret or an emailed code.
/// </summary>
public sealed record ProtectedState
{
    public const int MaxLength = 2048;

    public ProtectedState(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidValueException("Protected state is required.");
        }

        if (value.Length > MaxLength)
        {
            throw new InvalidValueException($"Protected state must be {MaxLength} characters or fewer.");
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => "[protected]";
}
