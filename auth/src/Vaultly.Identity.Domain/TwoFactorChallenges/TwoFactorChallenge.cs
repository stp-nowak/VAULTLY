using Vaultly.Core;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges.Events;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.TwoFactorChallenges;

/// <summary>
/// The second step of a sign-in: the user passed the first (password or provider) and must now enter a code from
/// one of their two-factor methods or a recovery code. The browser holds a cookie of which only the hash is stored;
/// the challenge expires with the sign-in and locks after <see cref="MaxFailedAttempts"/> wrong codes.
/// </summary>
public sealed class TwoFactorChallenge : AggregateRoot
{
    public const int MaxFailedAttempts = 5;

    private readonly List<TwoFactorChallengeStep> _steps = new();

    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private TwoFactorChallenge()
    {
    }

    public TwoFactorChallengeId Id { get; private set; }
    public UserId UserId { get; private set; }
    public AuthorizationRequestId AuthorizationRequestId { get; private set; }

    /// <summary>How the user passed the first step; the session started afterwards records it.</summary>
    public AuthMethod AuthMethod { get; private set; } = null!;

    public TokenHash TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }
    public TwoFactorMethod? ActiveMethod { get; private set; }
    public DateTimeOffset? PassedAt { get; private set; }

    public IReadOnlyCollection<TwoFactorChallengeStep> Steps => _steps.AsReadOnly();

    public bool IsLocked => FailedAttempts >= MaxFailedAttempts;
    public TwoFactorChallengeStep? ActiveStep => ActiveMethod is { } method ? StepFor(method) : null;

    public static TwoFactorChallenge Issue(
        UserId userId,
        AuthorizationRequestId authorizationRequestId,
        AuthMethod authMethod,
        TokenHash tokenHash,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
    {
        if (expiresAt <= now)
        {
            throw new InvalidValueException("A two-factor challenge must expire in the future.");
        }

        var challenge = new TwoFactorChallenge
        {
            Id = TwoFactorChallengeId.New(),
            UserId = userId,
            AuthorizationRequestId = authorizationRequestId,
            AuthMethod = authMethod,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = expiresAt,
        };

        challenge.RaiseDomainEvent(new TwoFactorChallengeIssued(challenge.Id, userId));
        return challenge;
    }

    public bool IsPending(DateTimeOffset now) => PassedAt is null && !IsLocked && ExpiresAt > now;

    public void EnsurePending(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            throw new TwoFactorChallengeExpiredException();
        }
    }

    public TwoFactorChallengeStep? StepFor(TwoFactorMethod method) => _steps.SingleOrDefault(x => x.Method == method);

    /// <summary>
    /// Starts (or restarts) the step of a method and makes it the active one. A method that sends codes cannot send
    /// another before its step's resend time.
    /// </summary>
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
            RaiseDomainEvent(new TwoFactorChallengeLocked(Id, UserId));
        }
    }

    public void Pass(DateTimeOffset now)
    {
        EnsurePending(now);
        PassedAt = now;
        RaiseDomainEvent(new TwoFactorChallengePassed(Id, UserId));
    }
}
