using NUnit.Framework;

using Vaultly.Core;
using Vaultly.Identity.Domain.PasswordResets;
using Vaultly.Identity.Domain.PasswordResets.Events;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.Events;
using Vaultly.Identity.Domain.Users.Passwords;
using Vaultly.Identity.Domain.Users.Passwords.Events;

namespace Vaultly.Identity.Domain.Tests;

[TestFixture]
public sealed class PasswordResetTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ExpiresAt = Now.AddMinutes(30);

    [Test]
    public void Issue_CreatesAPendingLinkAndRaisesAnEvent()
    {
        var userId = UserId.New();

        var reset = PasswordReset.Issue(userId, new TokenHash("hash:link"), Now, ExpiresAt);

        Assert.Multiple(() =>
        {
            Assert.That(reset.UserId, Is.EqualTo(userId));
            Assert.That(reset.IsPending(Now), Is.True);
            Assert.That(reset.DomainEvents.OfType<PasswordResetRequested>().Single().ExpiresAt, Is.EqualTo(ExpiresAt));
        });
    }

    [Test]
    public void Issue_ThatAlreadyExpired_IsRefused()
        => Assert.Throws<InvalidValueException>(() => PasswordReset.Issue(UserId.New(), new TokenHash("hash:link"), Now, Now));

    [Test]
    public void AllowsAnotherAt_OnlyAfterTheResendInterval()
    {
        var reset = Issue();

        Assert.Multiple(() =>
        {
            Assert.That(reset.AllowsAnotherAt(Now + PasswordReset.ResendInterval - TimeSpan.FromSeconds(1)), Is.False);
            Assert.That(reset.AllowsAnotherAt(Now + PasswordReset.ResendInterval), Is.True);
        });
    }

    [Test]
    public void Redeem_APendingLink_MarksItUsed()
    {
        var reset = Issue();

        reset.Redeem(Now.AddMinutes(5));

        Assert.Multiple(() =>
        {
            Assert.That(reset.UsedAt, Is.EqualTo(Now.AddMinutes(5)));
            Assert.That(reset.IsPending(Now.AddMinutes(5)), Is.False);
            Assert.That(reset.DomainEvents.OfType<PasswordResetCompleted>(), Has.Exactly(1).Items);
        });
    }

    [Test]
    public void Redeem_Twice_IsRefusedTheSecondTime()
    {
        var reset = Issue();
        reset.Redeem(Now);

        Assert.Throws<PasswordResetLinkInvalidException>(() => reset.Redeem(Now));
    }

    [Test]
    public void Redeem_AfterExpiry_IsRefused()
        => Assert.Throws<PasswordResetLinkInvalidException>(() => Issue().Redeem(ExpiresAt));

    [Test]
    public void Redeem_AfterCancel_IsRefused()
    {
        var reset = Issue();
        reset.Cancel(Now);

        Assert.Throws<PasswordResetLinkInvalidException>(() => reset.Redeem(Now));
    }

    [Test]
    public void Cancel_APendingLink_StopsItAndRaisesAnEvent()
    {
        var reset = Issue();

        reset.Cancel(Now.AddMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(reset.CancelledAt, Is.EqualTo(Now.AddMinutes(1)));
            Assert.That(reset.DomainEvents.OfType<PasswordResetCancelled>(), Has.Exactly(1).Items);
        });
    }

    [Test]
    public void Cancel_AUsedLink_ChangesNothing()
    {
        var reset = Issue();
        reset.Redeem(Now);

        reset.Cancel(Now);

        Assert.Multiple(() =>
        {
            Assert.That(reset.CancelledAt, Is.Null);
            Assert.That(reset.DomainEvents.OfType<PasswordResetCancelled>(), Is.Empty);
        });
    }

    [Test]
    public void UserResetPassword_SetsThePasswordVerifiesTheEmailAndResumesSignIn()
    {
        var user = User.RegisterWithPassword(new EmailAddress("ada@example.com"), new PersonName("Ada"), new PasswordHash("old"), Now);
        for (var attempt = 0; attempt < User.MaxFailedSignIns; attempt++)
        {
            user.RecordFailedSignIn(Now);
        }

        user.ResetPassword(new PasswordHash("new"));

        Assert.Multiple(() =>
        {
            Assert.That(user.PasswordHash, Is.EqualTo(new PasswordHash("new")));
            Assert.That(user.EmailVerified, Is.True);
            Assert.That(user.IsLockedOut(Now), Is.False);
            Assert.That(user.DomainEvents.OfType<UserPasswordSet>(), Has.Exactly(1).Items);
            Assert.That(user.DomainEvents.OfType<UserProfileUpdated>().Single().EmailVerified, Is.True);
        });
    }

    [Test]
    public void UserResetPassword_ForAnAccountWithoutPassword_GivesItItsFirstPassword()
    {
        var user = User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now);

        user.ResetPassword(new PasswordHash("new"));

        Assert.Multiple(() =>
        {
            Assert.That(user.HasPassword, Is.True);
            Assert.That(user.DomainEvents.OfType<UserProfileUpdated>(), Is.Empty);
        });
    }

    private static PasswordReset Issue() => PasswordReset.Issue(UserId.New(), new TokenHash("hash:link"), Now, ExpiresAt);
}
