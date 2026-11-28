using Vaultly.Core;
using Vaultly.Identity.Domain.PasswordResets.Events;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.PasswordResets;

/// <summary>
/// An emailed password reset link. Only the hash of its token is stored; it works once, until it expires or is
/// cancelled. A user has at most one pending link: issuing a new one cancels the previous.
/// </summary>
public sealed class PasswordReset : AggregateRoot
{
    /// <summary>Minimum time between two links for one user, so nobody can flood the owner's inbox.</summary>
    public static readonly TimeSpan ResendInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private PasswordReset()
    {
    }

    public PasswordResetId Id { get; private set; }
    public UserId UserId { get; private set; }
    public TokenHash TokenHash { get; private set; } = null!;
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? UsedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    public static PasswordReset Issue(UserId userId, TokenHash tokenHash, DateTimeOffset now, DateTimeOffset expiresAt)
    {
        if (expiresAt <= now)
        {
            throw new InvalidValueException("A password reset link must expire in the future.");
        }

        var reset = new PasswordReset
        {
            Id = PasswordResetId.New(),
            UserId = userId,
            TokenHash = tokenHash,
            IssuedAt = now,
            ExpiresAt = expiresAt,
        };

        reset.RaiseDomainEvent(new PasswordResetRequested(reset.Id, userId, expiresAt));
        return reset;
    }

    public bool IsPending(DateTimeOffset now) => UsedAt is null && CancelledAt is null && ExpiresAt > now;

    /// <summary>Whether <see cref="ResendInterval"/> has passed since this link, so another may be sent.</summary>
    public bool AllowsAnotherAt(DateTimeOffset now) => now >= IssuedAt + ResendInterval;

    /// <summary>Uses the link to set a new password; throws <see cref="PasswordResetLinkInvalidException"/> unless it is pending.</summary>
    public void Redeem(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            throw new PasswordResetLinkInvalidException();
        }

        UsedAt = now;
        RaiseDomainEvent(new PasswordResetCompleted(Id, UserId));
    }

    /// <summary>Stops a pending link from working (replaced by a newer one, or its recipient did not ask for it).</summary>
    public void Cancel(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            return;
        }

        CancelledAt = now;
        RaiseDomainEvent(new PasswordResetCancelled(Id, UserId));
    }
}
