using NUnit.Framework;

using Vaultly.Core;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.SignInThrottles.Events;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.Tests;

[TestFixture]
public sealed class SignInThrottleTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void RecordFailure_LocksTheSourceAfterTooManyInARow()
    {
        var throttle = SignInThrottle.Start(UserId.New(), SignInSource.ForAddress("203.0.113.7"));

        for (var attempt = 1; attempt < SignInThrottle.MaxFailures; attempt++)
        {
            throttle.RecordFailure(Now);
        }

        Assert.That(throttle.IsLockedOut(Now), Is.False);

        throttle.RecordFailure(Now);

        var lockedOut = throttle.DomainEvents.OfType<SignInSourceLockedOut>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(throttle.IsLockedOut(Now), Is.True);
            Assert.That(throttle.IsLockedOut(Now + SignInThrottle.LockoutDuration), Is.False);
            Assert.That(lockedOut.SourceKind, Is.EqualTo(SignInSourceKind.Address));
            Assert.That(lockedOut.LockedUntil, Is.EqualTo(Now + SignInThrottle.LockoutDuration));
        });
    }

    [Test]
    public void Start_KeepsTheSource()
    {
        var deviceId = KnownDeviceId.New();

        var throttle = SignInThrottle.Start(UserId.New(), SignInSource.ForDevice(deviceId));

        Assert.That(throttle.Source, Is.EqualTo(new SignInSource(SignInSourceKind.KnownDevice, deviceId.ToString())));
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void ForAddress_WithoutAnAddress_GroupsTheAttemptsAsUnknown(string? address)
        => Assert.That(SignInSource.ForAddress(address).Key, Is.EqualTo("unknown"));

    [Test]
    public void Source_RejectsKeysThatAreTooLong()
        => Assert.Throws<InvalidValueException>(() => _ = new SignInSource(SignInSourceKind.Address, new string('1', SignInSource.MaxKeyLength + 1)));

    [Test]
    public void KnownDevice_MarkUsed_UpdatesWhenItWasLastUsed()
    {
        var device = KnownDevice.Register(UserId.New(), new TokenHash("hash:device"), Now);

        device.MarkUsed(Now.AddDays(2));

        Assert.Multiple(() =>
        {
            Assert.That(device.CreatedAt, Is.EqualTo(Now));
            Assert.That(device.LastUsedAt, Is.EqualTo(Now.AddDays(2)));
        });
    }
}
