using Vaultly.Core;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.KnownDevices;

/// <summary>
/// A browser a user has signed in from with their password, recognised by a long-lived device cookie of which only
/// the hash is stored. Wrong passwords from a known device count only against that device, so failures from anywhere
/// else can never pause it. The user may also trust it to skip the two-factor step for a while.
/// </summary>
public sealed class KnownDevice : AggregateRoot
{
    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private KnownDevice()
    {
    }

    public KnownDeviceId Id { get; private set; }
    public UserId UserId { get; private set; }
    public TokenHash TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastUsedAt { get; private set; }

    /// <summary>Until when signing in from this browser skips the two-factor step.</summary>
    public DateTimeOffset? TwoFactorTrustedUntil { get; private set; }

    public static KnownDevice Register(UserId userId, TokenHash tokenHash, DateTimeOffset now)
        => new()
        {
            Id = KnownDeviceId.New(),
            UserId = userId,
            TokenHash = tokenHash,
            CreatedAt = now,
            LastUsedAt = now,
        };

    public void MarkUsed(DateTimeOffset now) => LastUsedAt = now;

    public void TrustForTwoFactor(DateTimeOffset until) => TwoFactorTrustedUntil = until;

    public bool IsTrustedForTwoFactor(DateTimeOffset now) => TwoFactorTrustedUntil > now;

    public void ForgetTwoFactorTrust() => TwoFactorTrustedUntil = null;
}
