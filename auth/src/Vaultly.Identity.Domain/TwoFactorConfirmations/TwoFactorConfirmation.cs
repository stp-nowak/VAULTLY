using Vaultly.Core;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Events;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.TwoFactorConfirmations;

/// <summary>
/// A signed-in user proving with a second factor that it is them before changing their two-step verification
/// (turning a method off, new recovery codes). It belongs to one session, works once, expires, and locks after
/// <see cref="MaxFailedAttempts"/> wrong codes; a locked one keeps the session from starting another until it
/// expires, so a stolen session cannot keep guessing.
/// </summary>
public sealed class TwoFactorConfirmation : AggregateRoot
{
    public const int MaxFailedAttempts = 5;

    private readonly List<TwoFactorChallengeStep> _steps = new();

    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private TwoFactorConfirmation()
    {
    }

    public TwoFactorConfirmationId Id { get; private set; }
    public UserId UserId { get; private set; }
    public SessionId SessionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }
    public TwoFactorMethod? ActiveMethod { get; private set; }
    public DateTimeOffset? ConfirmedAt { get; private set; }

    public IReadOnlyCollection<TwoFactorChallengeStep> Steps => _steps.AsReadOnly();

    public bool IsLocked => FailedAttempts >= MaxFailedAttempts;
    public TwoFactorChallengeStep? ActiveStep => ActiveMethod is { } method ? StepFor(method) : null;

    /// <summary>
    /// Starts a confirmation in a session; throws <see cref="TwoFactorConfirmationLockedException"/> while the
    /// session's <paramref name="previous"/> one is locked and not yet expired.
    /// </summary>
    public static TwoFactorConfirmation Start(
        UserId userId,
        SessionId sessionId,
        TwoFactorConfirmation? previous,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
    {
        if (previous is { IsLocked: true } && previous.ExpiresAt > now)
        {
            throw new TwoFactorConfirmationLockedException(previous.ExpiresAt);
        }

        if (expiresAt <= now)
        {
            throw new InvalidValueException("A two-factor confirmation must expire in the future.");
        }

        return new TwoFactorConfirmation
        {
            Id = TwoFactorConfirmationId.New(),
            UserId = userId,
            SessionId = sessionId,
            CreatedAt = now,
            ExpiresAt = expiresAt,
        };
    }

    public bool IsPending(DateTimeOffset now) => ConfirmedAt is null && !IsLocked && ExpiresAt > now;

    public void EnsurePending(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            throw new TwoFactorConfirmationExpiredException();
        }
    }

    public TwoFactorChallengeStep? StepFor(TwoFactorMethod method) => _steps.SingleOrDefault(x => x.Method == method);

    /// <summary>
    /// Throws unless a step of this method may start now. Check it before sending anything: a refused step must not
    /// have sent a code.
    /// </summary>
    public void EnsureCanStartStep(TwoFactorMethod method, DateTimeOffset now)
    {
        EnsurePending(now);
        if (StepFor(method)?.ResendAvailableAt is { } availableAt && availableAt > now)
        {
            throw new TwoFactorResendTooSoonException(availableAt);
        }
    }

    /// <summary>Starts (or restarts) the step of a method and makes it the active one.</summary>
    public void StartStep(TwoFactorMethod method, ProtectedState? state, TimeSpan? resendInterval, DateTimeOffset now)
    {
        EnsureCanStartStep(method, now);
        var existing = StepFor(method);
        if (existing is not null)
        {
            _steps.Remove(existing);
        }

        _steps.Add(TwoFactorChallengeStep.Start(method, state, resendInterval, now));
        ActiveMethod = method;
    }

    /// <summary>Goes back to a method already started, keeping its code; <c>false</c> when it was never started.</summary>
    public bool TryResume(TwoFactorMethod method, DateTimeOffset now)
    {
        EnsurePending(now);
        if (StepFor(method) is null)
        {
            return false;
        }

        ActiveMethod = method;
        return true;
    }

    public void RecordFailedAttempt(DateTimeOffset now)
    {
        EnsurePending(now);
        FailedAttempts++;
        if (IsLocked)
        {
            RaiseDomainEvent(new TwoFactorConfirmationLocked(Id, UserId));
        }
    }

    public void Confirm(DateTimeOffset now)
    {
        EnsurePending(now);
        ConfirmedAt = now;
    }
}
