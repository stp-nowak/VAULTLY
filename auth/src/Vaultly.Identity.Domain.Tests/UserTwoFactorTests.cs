using NUnit.Framework;

using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Events;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Domain.Tests;

[TestFixture]
public sealed class UserTwoFactorTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly ProtectedState Secret = new("protected-secret");

    [Test]
    public void EnableTwoFactor_MakesTheFirstMethodTheDefault()
    {
        var user = NewUser();

        user.EnableTwoFactor(TwoFactorMethod.Email, state: null, Now);
        user.EnableTwoFactor(TwoFactorMethod.Authenticator, Secret, Now);

        Assert.Multiple(() =>
        {
            Assert.That(user.HasTwoFactor, Is.True);
            Assert.That(user.DefaultTwoFactorMethod, Is.EqualTo(TwoFactorMethod.Email));
            Assert.That(user.EnabledTwoFactorMethods, Is.EqualTo(new[] { TwoFactorMethod.Authenticator, TwoFactorMethod.Email }));
            Assert.That(user.GetTwoFactorCredential(TwoFactorMethod.Authenticator).State, Is.EqualTo(Secret));
            Assert.That(user.DomainEvents.OfType<TwoFactorEnabled>().Select(x => x.Method),
                Is.EqualTo(new[] { TwoFactorMethod.Email, TwoFactorMethod.Authenticator }));
        });
    }

    [Test]
    public void EnableTwoFactor_Twice_Throws()
    {
        var user = WithMethods(TwoFactorMethod.Email);

        Assert.Throws<TwoFactorMethodAlreadyEnabledException>(() => user.EnableTwoFactor(TwoFactorMethod.Email, null, Now));
    }

    [Test]
    public void DisableTwoFactor_MovesTheDefaultToAnotherMethod()
    {
        var user = WithMethods(TwoFactorMethod.Email, TwoFactorMethod.Authenticator);
        user.ReplaceRecoveryCodes([Hash("a")]);

        user.DisableTwoFactor(TwoFactorMethod.Email);

        Assert.Multiple(() =>
        {
            Assert.That(user.DefaultTwoFactorMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.That(user.UnusedRecoveryCodes, Is.EqualTo(1));
        });
    }

    [Test]
    public void DisableTwoFactor_TheLastMethod_TurnsTwoFactorOffWithItsRecoveryCodes()
    {
        var user = WithMethods(TwoFactorMethod.Authenticator);
        user.ReplaceRecoveryCodes([Hash("a"), Hash("b")]);

        user.DisableTwoFactor(TwoFactorMethod.Authenticator);

        Assert.Multiple(() =>
        {
            Assert.That(user.HasTwoFactor, Is.False);
            Assert.That(user.DefaultTwoFactorMethod, Is.Null);
            Assert.That(user.RecoveryCodes, Is.Empty);
        });
    }

    [Test]
    public void DisableTwoFactor_ForAMethodThatIsOff_Throws()
        => Assert.Throws<TwoFactorMethodNotEnabledException>(() => NewUser().DisableTwoFactor(TwoFactorMethod.Email));

    [Test]
    public void ChooseDefaultTwoFactorMethod_OnlyAcceptsEnabledMethods()
    {
        var user = WithMethods(TwoFactorMethod.Email, TwoFactorMethod.Authenticator);

        user.ChooseDefaultTwoFactorMethod(TwoFactorMethod.Authenticator);

        Assert.Multiple(() =>
        {
            Assert.That(user.DefaultTwoFactorMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.Throws<TwoFactorMethodNotEnabledException>(() => WithMethods(TwoFactorMethod.Email).ChooseDefaultTwoFactorMethod(TwoFactorMethod.Authenticator));
        });
    }

    [Test]
    public void ReplaceRecoveryCodes_WithoutTwoFactor_Throws()
        => Assert.Throws<TwoFactorNotEnabledException>(() => NewUser().ReplaceRecoveryCodes([Hash("a")]));

    [Test]
    public void DiscardRecoveryCodes_RemovesThemAll()
    {
        var user = WithMethods(TwoFactorMethod.Authenticator);
        user.ReplaceRecoveryCodes([Hash("a"), Hash("b")]);

        user.DiscardRecoveryCodes();

        Assert.That(user.RecoveryCodes, Is.Empty);
    }

    [Test]
    public void RedeemRecoveryCode_WorksOnce()
    {
        var user = WithMethods(TwoFactorMethod.Authenticator);
        user.ReplaceRecoveryCodes([Hash("a"), Hash("b")]);

        var first = user.RedeemRecoveryCode(Hash("a"), Now);
        var again = user.RedeemRecoveryCode(Hash("a"), Now);
        var unknown = user.RedeemRecoveryCode(Hash("z"), Now);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.True);
            Assert.That(again, Is.False);
            Assert.That(unknown, Is.False);
            Assert.That(user.UnusedRecoveryCodes, Is.EqualTo(1));
            Assert.That(user.DomainEvents.OfType<RecoveryCodeRedeemed>().Single().CodesLeft, Is.EqualTo(1));
        });
    }

    [Test]
    public void ReplaceRecoveryCodes_DropsTheOldOnes()
    {
        var user = WithMethods(TwoFactorMethod.Authenticator);
        user.ReplaceRecoveryCodes([Hash("a")]);

        user.ReplaceRecoveryCodes([Hash("b"), Hash("c")]);

        Assert.Multiple(() =>
        {
            Assert.That(user.RedeemRecoveryCode(Hash("a"), Now), Is.False);
            Assert.That(user.UnusedRecoveryCodes, Is.EqualTo(2));
        });
    }

    [Test]
    public void UpdateTwoFactorState_KeepsTheProvidersNewState()
    {
        var user = WithMethods(TwoFactorMethod.Authenticator);
        var updated = new ProtectedState("updated");

        user.UpdateTwoFactorState(TwoFactorMethod.Authenticator, updated);

        Assert.That(user.GetTwoFactorCredential(TwoFactorMethod.Authenticator).State, Is.EqualTo(updated));
    }

    [Test]
    public void ConfirmEmailVerified_VerifiesAnUnverifiedEmail()
    {
        var user = NewUser();

        user.ConfirmEmailVerified();

        Assert.That(user.EmailVerified, Is.True);
    }

    private static User NewUser()
        => User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: false, Now);

    private static User WithMethods(params TwoFactorMethod[] methods)
    {
        var user = NewUser();
        foreach (var method in methods)
        {
            user.EnableTwoFactor(method, method == TwoFactorMethod.Authenticator ? Secret : null, Now);
        }

        return user;
    }

    private static TokenHash Hash(string value) => new($"hash:{value}");
}
