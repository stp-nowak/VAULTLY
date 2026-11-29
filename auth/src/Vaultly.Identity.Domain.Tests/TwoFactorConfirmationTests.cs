using NUnit.Framework;

using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Events;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.Tests;

[TestFixture]
public sealed class TwoFactorConfirmationTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Resend = TimeSpan.FromMinutes(1);
    private static readonly UserId User = UserId.New();
    private static readonly SessionId Session = SessionId.New();

    [Test]
    public void Start_IsPendingWithoutAnActiveMethod()
    {
        var confirmation = Start();

        Assert.Multiple(() =>
        {
            Assert.That(confirmation.IsPending(Now), Is.True);
            Assert.That(confirmation.IsPending(Now.AddMinutes(10)), Is.False);
            Assert.That(confirmation.ActiveStep, Is.Null);
        });
    }

    [Test]
    public void Start_WhileThePreviousOneIsLocked_Throws()
    {
        var locked = Locked();

        var exception = Assert.Throws<TwoFactorConfirmationLockedException>(() => Start(previous: locked, now: Now.AddMinutes(1)));
        Assert.That(exception!.AvailableAt, Is.EqualTo(locked.ExpiresAt));
    }

    [Test]
    public void Start_AfterTheLockedOneExpired_IsAllowed()
        => Assert.That(Start(previous: Locked(), now: Now.AddMinutes(10)).IsPending(Now.AddMinutes(10)), Is.True);

    [Test]
    public void StartStep_BeforeTheResendTime_Throws()
    {
        var confirmation = Start();
        confirmation.StartStep(TwoFactorMethod.Email, new ProtectedState("code"), Resend, Now);

        Assert.Throws<TwoFactorResendTooSoonException>(
            () => confirmation.StartStep(TwoFactorMethod.Email, new ProtectedState("again"), Resend, Now.AddSeconds(30)));
    }

    [Test]
    public void TryResume_GoesBackToAStartedMethodKeepingItsState()
    {
        var confirmation = Start();
        confirmation.StartStep(TwoFactorMethod.Email, new ProtectedState("code"), Resend, Now);
        confirmation.StartStep(TwoFactorMethod.Authenticator, null, null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(confirmation.TryResume(TwoFactorMethod.Email, Now), Is.True);
            Assert.That(confirmation.ActiveStep!.State, Is.EqualTo(new ProtectedState("code")));
        });
    }

    [Test]
    public void RecordFailedAttempt_LocksAfterTheLimit()
    {
        var confirmation = Locked();

        Assert.Multiple(() =>
        {
            Assert.That(confirmation.IsPending(Now), Is.False);
            Assert.That(confirmation.DomainEvents.OfType<TwoFactorConfirmationLocked>().Count(), Is.EqualTo(1));
            Assert.Throws<TwoFactorConfirmationExpiredException>(() => confirmation.Confirm(Now));
        });
    }

    [Test]
    public void Confirm_WorksOnce()
    {
        var confirmation = Start();

        confirmation.Confirm(Now);

        Assert.Throws<TwoFactorConfirmationExpiredException>(() => confirmation.Confirm(Now));
    }

    private static TwoFactorConfirmation Start(TwoFactorConfirmation? previous = null, DateTimeOffset? now = null)
        => TwoFactorConfirmation.Start(User, Session, previous, now ?? Now, (now ?? Now).AddMinutes(10));

    private static TwoFactorConfirmation Locked()
    {
        var confirmation = Start();
        for (var i = 0; i < TwoFactorConfirmation.MaxFailedAttempts; i++)
        {
            confirmation.RecordFailedAttempt(Now);
        }

        return confirmation;
    }
}
