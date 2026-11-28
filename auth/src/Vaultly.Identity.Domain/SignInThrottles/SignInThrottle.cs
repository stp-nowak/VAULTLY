using Vaultly.Core;
using Vaultly.Identity.Domain.SignInThrottles.Events;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.SignInThrottles;

/// <summary>
/// Wrong passwords in a row for one account from one <see cref="SignInSource"/>. The <see cref="MaxFailures"/>th
/// pauses password sign-in for that source only, so whoever guesses from elsewhere cannot lock the owner out.
/// </summary>
public sealed class SignInThrottle : AggregateRoot
{
    public const int MaxFailures = 5;

    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private SignInThrottle()
    {
    }

    public SignInThrottleId Id { get; private set; }
    public UserId UserId { get; private set; }
    public SignInSourceKind SourceKind { get; private set; }
    public string SourceKey { get; private set; } = null!;
    public int FailedCount { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }

    public SignInSource Source => new(SourceKind, SourceKey);

    public static SignInThrottle Start(UserId userId, SignInSource source)
        => new() { Id = SignInThrottleId.New(), UserId = userId, SourceKind = source.Kind, SourceKey = source.Key };

    public bool IsLockedOut(DateTimeOffset now) => LockedUntil > now;

    public void RecordFailure(DateTimeOffset now)
    {
        FailedCount++;
        if (FailedCount < MaxFailures)
        {
            return;
        }

        FailedCount = 0;
        LockedUntil = now + LockoutDuration;
        RaiseDomainEvent(new SignInSourceLockedOut(UserId, SourceKind, LockedUntil.Value));
    }
}
