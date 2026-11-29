using NUnit.Framework;

using Vaultly.Core;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.TwoFactorSetups;
using Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.Tests;

[TestFixture]
public sealed class TwoFactorSetupTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Resend = TimeSpan.FromMinutes(1);

    [Test]
    public void Start_IsPendingUntilItExpires()
    {
        var setup = Start();

        Assert.Multiple(() =>
        {
            Assert.That(setup.IsPending(Now), Is.True);
            Assert.That(setup.IsPending(Now.AddMinutes(10)), Is.False);
            Assert.That(setup.ResendAvailableAt, Is.EqualTo(Now + Resend));
        });
    }

    [Test]
    public void Start_ThatAlreadyExpired_Throws()
        => Assert.Throws<InvalidValueException>(() => TwoFactorSetup.Start(UserId.New(), TwoFactorMethod.Email, null, null, Now, Now));

    [Test]
    public void Restart_BeforeTheResendTime_Throws()
    {
        var setup = Start();

        var exception = Assert.Throws<TwoFactorResendTooSoonException>(
            () => setup.Restart(new ProtectedState("new"), Resend, Now.AddSeconds(30), Now.AddMinutes(10)));
        Assert.That(exception!.AvailableAt, Is.EqualTo(Now + Resend));
    }

    [Test]
    public void Restart_StartsOverWithNewStateAndNoWrongCodes()
    {
        var setup = Start();
        setup.RecordFailedAttempt(Now);
        var later = Now.AddMinutes(2);

        setup.Restart(new ProtectedState("new"), Resend, later, later.AddMinutes(10));

        Assert.Multiple(() =>
        {
            Assert.That(setup.State, Is.EqualTo(new ProtectedState("new")));
            Assert.That(setup.FailedAttempts, Is.Zero);
            Assert.That(setup.ExpiresAt, Is.EqualTo(later.AddMinutes(10)));
        });
    }

    [Test]
    public void Restart_OfALockedSetup_IsAllowedAtOnce()
    {
        var setup = Start();
        for (var i = 0; i < TwoFactorSetup.MaxFailedAttempts; i++)
        {
            setup.RecordFailedAttempt(Now);
        }

        setup.Restart(new ProtectedState("new"), Resend, Now.AddSeconds(1), Now.AddMinutes(10));

        Assert.That(setup.IsPending(Now.AddSeconds(1)), Is.True);
    }

    [Test]
    public void RecordFailedAttempt_LocksAfterTheLimit()
    {
        var setup = Start();
        for (var i = 0; i < TwoFactorSetup.MaxFailedAttempts; i++)
        {
            setup.RecordFailedAttempt(Now);
        }

        Assert.Multiple(() =>
        {
            Assert.That(setup.IsLocked, Is.True);
            Assert.Throws<TwoFactorSetupExpiredException>(() => setup.EnsurePending(Now));
        });
    }

    [Test]
    public void Complete_DropsTheStateAndWorksOnce()
    {
        var setup = Start();

        setup.Complete(Now);

        Assert.Multiple(() =>
        {
            Assert.That(setup.State, Is.Null);
            Assert.That(setup.CompletedAt, Is.EqualTo(Now));
            Assert.Throws<TwoFactorSetupExpiredException>(() => setup.Complete(Now));
        });
    }

    private static TwoFactorSetup Start()
        => TwoFactorSetup.Start(UserId.New(), TwoFactorMethod.Email, new ProtectedState("code"), Resend, Now, Now.AddMinutes(10));
}
