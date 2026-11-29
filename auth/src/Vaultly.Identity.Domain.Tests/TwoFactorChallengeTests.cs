using NUnit.Framework;

using Vaultly.Core;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.TwoFactorChallenges.Events;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.Tests;

[TestFixture]
public sealed class TwoFactorChallengeTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Resend = TimeSpan.FromMinutes(1);

    [Test]
    public void Issue_StartsPendingWithoutAnActiveMethod()
    {
        var challenge = Issue();

        Assert.Multiple(() =>
        {
            Assert.That(challenge.IsPending(Now), Is.True);
            Assert.That(challenge.IsPending(Now.AddMinutes(10)), Is.False);
            Assert.That(challenge.ActiveStep, Is.Null);
            Assert.That(challenge.DomainEvents.OfType<TwoFactorChallengeIssued>().Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Issue_ThatAlreadyExpired_Throws()
        => Assert.Throws<InvalidValueException>(() => TwoFactorChallenge.Issue(
            UserId.New(), AuthorizationRequestId.New(), new AuthMethod("password"), new TokenHash("hash"), Now, Now));

    [Test]
    public void StartStep_MakesTheMethodActive()
    {
        var challenge = Issue();
        var state = new ProtectedState("code");

        challenge.StartStep(TwoFactorMethod.Email, state, Resend, Now);

        Assert.Multiple(() =>
        {
            Assert.That(challenge.ActiveMethod, Is.EqualTo(TwoFactorMethod.Email));
            Assert.That(challenge.ActiveStep!.State, Is.EqualTo(state));
            Assert.That(challenge.ActiveStep.ResendAvailableAt, Is.EqualTo(Now + Resend));
        });
    }

    [Test]
    public void StartStep_AgainBeforeTheResendTime_Throws()
    {
        var challenge = Issue();
        challenge.StartStep(TwoFactorMethod.Email, new ProtectedState("first"), Resend, Now);

        var ex = Assert.Throws<TwoFactorResendTooSoonException>(() =>
            challenge.StartStep(TwoFactorMethod.Email, new ProtectedState("second"), Resend, Now.AddSeconds(30)));

        Assert.That(ex!.AvailableAt, Is.EqualTo(Now + Resend));
    }

    [Test]
    public void StartStep_AgainAfterTheResendTime_ReplacesTheCode()
    {
        var challenge = Issue();
        challenge.StartStep(TwoFactorMethod.Email, new ProtectedState("first"), Resend, Now);

        challenge.StartStep(TwoFactorMethod.Email, new ProtectedState("second"), Resend, Now + Resend);

        Assert.Multiple(() =>
        {
            Assert.That(challenge.Steps, Has.Count.EqualTo(1));
            Assert.That(challenge.ActiveStep!.State, Is.EqualTo(new ProtectedState("second")));
        });
    }

    [Test]
    public void StartStep_ForAMethodThatSendsNothing_CanAlwaysRestart()
    {
        var challenge = Issue();
        challenge.StartStep(TwoFactorMethod.Authenticator, null, resendInterval: null, Now);

        Assert.DoesNotThrow(() => challenge.StartStep(TwoFactorMethod.Authenticator, null, resendInterval: null, Now));
    }

    [Test]
    public void TryResume_ReturnsToAStartedMethodWithItsCode()
    {
        var challenge = Issue();
        challenge.StartStep(TwoFactorMethod.Email, new ProtectedState("code"), Resend, Now);
        challenge.StartStep(TwoFactorMethod.Authenticator, null, null, Now);

        var resumed = challenge.TryResume(TwoFactorMethod.Email, Now);

        Assert.Multiple(() =>
        {
            Assert.That(resumed, Is.True);
            Assert.That(challenge.ActiveStep!.State, Is.EqualTo(new ProtectedState("code")));
        });
    }

    [Test]
    public void TryResume_ForAMethodNeverStarted_ReturnsFalse()
        => Assert.That(Issue().TryResume(TwoFactorMethod.Email, Now), Is.False);

    [Test]
    public void RecordFailedAttempt_LocksTheChallengeAfterTooManyWrongCodes()
    {
        var challenge = Issue();

        for (var attempt = 0; attempt < TwoFactorChallenge.MaxFailedAttempts; attempt++)
        {
            challenge.RecordFailedAttempt(Now);
        }

        Assert.Multiple(() =>
        {
            Assert.That(challenge.IsLocked, Is.True);
            Assert.That(challenge.DomainEvents.OfType<TwoFactorChallengeLocked>().Count(), Is.EqualTo(1));
            Assert.Throws<TwoFactorChallengeExpiredException>(() => challenge.EnsurePending(Now));
            Assert.Throws<TwoFactorChallengeExpiredException>(() => challenge.Pass(Now));
        });
    }

    [Test]
    public void Pass_WorksOnce()
    {
        var challenge = Issue();

        challenge.Pass(Now);

        Assert.Multiple(() =>
        {
            Assert.That(challenge.PassedAt, Is.EqualTo(Now));
            Assert.Throws<TwoFactorChallengeExpiredException>(() => challenge.Pass(Now));
        });
    }

    [Test]
    public void KnownDevice_TrustForTwoFactor_LastsUntilItsEndOrUntilForgotten()
    {
        var device = KnownDevice.Register(UserId.New(), new TokenHash("hash"), Now);

        device.TrustForTwoFactor(Now.AddDays(30));

        Assert.Multiple(() =>
        {
            Assert.That(device.IsTrustedForTwoFactor(Now.AddDays(29)), Is.True);
            Assert.That(device.IsTrustedForTwoFactor(Now.AddDays(30)), Is.False);
        });

        device.ForgetTwoFactorTrust();

        Assert.That(device.IsTrustedForTwoFactor(Now), Is.False);
    }

    private static TwoFactorChallenge Issue()
        => TwoFactorChallenge.Issue(
            UserId.New(), AuthorizationRequestId.New(), new AuthMethod("password"), new TokenHash("hash"), Now, Now.AddMinutes(10));
}
