using Vaultly.Core;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Registrations.Events;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.Registrations;

/// <summary>
/// An emailed link that finishes creating an account for an email address, started from a sign-in. Only the hash of
/// its token is stored; it works once, until it expires or a newer link for the same email replaces it. Opening it
/// proves the email belongs to whoever finishes the registration.
/// </summary>
public sealed class Registration : AggregateRoot
{
    /// <summary>Minimum time between two links for one email, so nobody can flood its inbox.</summary>
    public static readonly TimeSpan ResendInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private Registration()
    {
    }

    public RegistrationId Id { get; private set; }
    public EmailAddress Email { get; private set; } = null!;
    public AuthorizationRequestId AuthorizationRequestId { get; private set; }
    public TokenHash TokenHash { get; private set; } = null!;
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    public static Registration Start(
        EmailAddress email,
        AuthorizationRequestId authorizationRequestId,
        TokenHash tokenHash,
        DateTimeOffset now,
        DateTimeOffset expiresAt)
    {
        if (expiresAt <= now)
        {
            throw new InvalidValueException("A registration link must expire in the future.");
        }

        var registration = new Registration
        {
            Id = RegistrationId.New(),
            Email = email,
            AuthorizationRequestId = authorizationRequestId,
            TokenHash = tokenHash,
            IssuedAt = now,
            ExpiresAt = expiresAt,
        };

        registration.RaiseDomainEvent(new RegistrationStarted(registration.Id, authorizationRequestId, expiresAt));
        return registration;
    }

    public bool IsPending(DateTimeOffset now) => CompletedAt is null && CancelledAt is null && ExpiresAt > now;

    /// <summary>Whether <see cref="ResendInterval"/> has passed since this link, so another may be sent.</summary>
    public bool AllowsAnotherAt(DateTimeOffset now) => now >= IssuedAt + ResendInterval;

    /// <summary>Uses the link to create the account; throws <see cref="RegistrationLinkInvalidException"/> unless it is pending.</summary>
    public void Complete(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            throw new RegistrationLinkInvalidException();
        }

        CompletedAt = now;
        RaiseDomainEvent(new RegistrationCompleted(Id));
    }

    /// <summary>Stops a pending link from working because a newer one for the same email replaces it.</summary>
    public void Cancel(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            return;
        }

        CancelledAt = now;
        RaiseDomainEvent(new RegistrationCancelled(Id));
    }
}
