using Vaultly.Identity.Domain.Sessions;

namespace Vaultly.Identity.Domain.Users.TwoFactor;

/// <summary>A one-time code that replaces any two-factor method once; only its hash is stored.</summary>
public sealed class RecoveryCode
{
    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private RecoveryCode()
    {
    }

    public TokenHash Hash { get; private set; } = null!;
    public DateTimeOffset? UsedAt { get; private set; }

    public bool IsUsed => UsedAt is not null;

    internal static RecoveryCode Create(TokenHash hash) => new() { Hash = hash };

    internal void MarkUsed(DateTimeOffset now) => UsedAt = now;
}
