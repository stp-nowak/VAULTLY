using Vaultly.Core;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.TwoFactorSetups;

/// <summary>
/// A two-factor method the user is turning on: the method is enabled only once the user enters a code that proves
/// the new method works (e.g. the app was set up with the key). One per user and method; starting again restarts it.
/// Expires and locks after <see cref="MaxFailedAttempts"/> wrong codes.
/// </summary>
public sealed class TwoFactorSetup : AggregateRoot
{
    public const int MaxFailedAttempts = 5;

    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private TwoFactorSetup()
    {
    }

    public TwoFactorSetupId Id { get; private set; }
    public UserId UserId { get; private set; }
    public TwoFactorMethod Method { get; private set; }

    /// <summary>What the method's provider needs to check the code, e.g. the new key, encrypted.</summary>
    public ProtectedState? State { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When a new code may be sent; <c>null</c> for methods that send nothing.</summary>
    public DateTimeOffset? ResendAvailableAt { get; private set; }

    public int FailedAttempts { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public bool IsLocked => FailedAttempts >= MaxFailedAttempts;

    public static TwoFactorSetup Start(
        UserId userId,
        TwoFactorMethod method,
        ProtectedState? state,
        TimeSpan? resendInterval,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
    {
        var setup = new TwoFactorSetup { Id = TwoFactorSetupId.New(), UserId = userId, Method = method };
        setup.Begin(state, resendInterval, now, expiresAt);
        return setup;
    }

    public bool IsPending(DateTimeOffset now) => CompletedAt is null && !IsLocked && ExpiresAt > now;

    /// <summary>
    /// Throws unless the setup may start again now. Check it before sending anything: a refused restart must not
    /// have sent a code.
    /// </summary>
    public void EnsureCanRestart(DateTimeOffset now)
    {
        if (IsPending(now) && ResendAvailableAt is { } availableAt && availableAt > now)
        {
            throw new TwoFactorResendTooSoonException(availableAt);
        }
    }

    /// <summary>Starts over with new provider state, e.g. a new key or a newly sent code.</summary>
    public void Restart(ProtectedState? state, TimeSpan? resendInterval, DateTimeOffset now, DateTimeOffset expiresAt)
    {
        EnsureCanRestart(now);
        Begin(state, resendInterval, now, expiresAt);
    }

    public void EnsurePending(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            throw new TwoFactorSetupExpiredException();
        }
    }

    public void RecordFailedAttempt(DateTimeOffset now)
    {
        EnsurePending(now);
        FailedAttempts++;
    }

    public void Complete(DateTimeOffset now)
    {
        EnsurePending(now);
        CompletedAt = now;
        State = null;
    }

    private void Begin(ProtectedState? state, TimeSpan? resendInterval, DateTimeOffset now, DateTimeOffset expiresAt)
    {
        if (expiresAt <= now)
        {
            throw new InvalidValueException("A two-factor setup must expire in the future.");
        }

        State = state;
        StartedAt = now;
        ExpiresAt = expiresAt;
        ResendAvailableAt = now + resendInterval;
        FailedAttempts = 0;
        CompletedAt = null;
    }
}
