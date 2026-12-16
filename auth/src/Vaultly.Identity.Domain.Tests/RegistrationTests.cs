using NUnit.Framework;

using Vaultly.Core;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Registrations.Events;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.Tests;

[TestFixture]
public sealed class RegistrationTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ExpiresAt = Now.AddMinutes(30);

    [Test]
    public void Start_CreatesAPendingLinkAndRaisesAnEvent()
    {
        var requestId = AuthorizationRequestId.New();

        var registration = Registration.Start(new EmailAddress("ada@example.com"), requestId, new TokenHash("hash:link"), Now, ExpiresAt);

        Assert.Multiple(() =>
        {
            Assert.That(registration.IsPending(Now), Is.True);
            Assert.That(registration.AuthorizationRequestId, Is.EqualTo(requestId));
            Assert.That(registration.DomainEvents.OfType<RegistrationStarted>().Single().ExpiresAt, Is.EqualTo(ExpiresAt));
        });
    }

    [Test]
    public void Start_ThatAlreadyExpired_IsRefused()
        => Assert.Throws<InvalidValueException>(() => Registration.Start(
            new EmailAddress("ada@example.com"), AuthorizationRequestId.New(), new TokenHash("hash:link"), Now, Now));

    [Test]
    public void AllowsAnotherAt_OnlyAfterTheResendInterval()
    {
        var registration = Start();

        Assert.Multiple(() =>
        {
            Assert.That(registration.AllowsAnotherAt(Now + Registration.ResendInterval - TimeSpan.FromSeconds(1)), Is.False);
            Assert.That(registration.AllowsAnotherAt(Now + Registration.ResendInterval), Is.True);
        });
    }

    [Test]
    public void Complete_APendingLink_MarksItCompleted()
    {
        var registration = Start();

        registration.Complete(Now.AddMinutes(5));

        Assert.Multiple(() =>
        {
            Assert.That(registration.CompletedAt, Is.EqualTo(Now.AddMinutes(5)));
            Assert.That(registration.IsPending(Now.AddMinutes(5)), Is.False);
            Assert.That(registration.DomainEvents.OfType<RegistrationCompleted>(), Has.Exactly(1).Items);
        });
    }

    [Test]
    public void Complete_Twice_IsRefused()
    {
        var registration = Start();
        registration.Complete(Now);

        Assert.Throws<RegistrationLinkInvalidException>(() => registration.Complete(Now));
    }

    [Test]
    public void Complete_AnExpiredLink_IsRefused()
        => Assert.Throws<RegistrationLinkInvalidException>(() => Start().Complete(ExpiresAt));

    [Test]
    public void Complete_ACancelledLink_IsRefused()
    {
        var registration = Start();
        registration.Cancel(Now);

        Assert.Throws<RegistrationLinkInvalidException>(() => registration.Complete(Now));
    }

    [Test]
    public void Cancel_AnUsedLink_ChangesNothing()
    {
        var registration = Start();
        registration.Complete(Now);

        registration.Cancel(Now.AddMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(registration.CancelledAt, Is.Null);
            Assert.That(registration.DomainEvents.OfType<RegistrationCancelled>(), Is.Empty);
        });
    }

    private static Registration Start()
        => Registration.Start(new EmailAddress("ada@example.com"), AuthorizationRequestId.New(), new TokenHash("hash:link"), Now, ExpiresAt);
}
