using System.Text.Json;

using NUnit.Framework;

using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Infrastructure.TwoFactor;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class TwoFactorMethodTests
{
    // RFC 6238 appendix B: the SHA-1 key "12345678901234567890", here in Base32.
    private const string RfcSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Test]
    public void EveryMethod_HasExactlyOneProvider()
    {
        var providers = new[] { typeof(TwoFactorMethods).Assembly, typeof(AuthenticatorProvider).Assembly }
            .SelectMany(x => x.GetTypes())
            .Where(x => x is { IsClass: true, IsAbstract: false } && typeof(ITwoFactorMethodProvider).IsAssignableFrom(x))
            .Select(x => (ITwoFactorMethodProvider)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(x))
            .Select(x => x.Method)
            .ToList();

        Assert.That(providers.Order(), Is.EqualTo(Enum.GetValues<TwoFactorMethod>().Order()));
    }

    [TestCase(59L, "287082")]
    [TestCase(1111111109L, "081804")]
    [TestCase(1234567890L, "005924")]
    public void Authenticator_AcceptsTheRfcCodes(long unixSeconds, string code)
    {
        var check = Authenticator().Check(State(lastTimeStep: 0), null, code, DateTimeOffset.FromUnixTimeSeconds(unixSeconds));

        Assert.That(check.Succeeded, Is.True);
    }

    [Test]
    public void Authenticator_AcceptsOneStepOfClockDrift()
        => Assert.That(Authenticator().Check(State(0), null, "081804", DateTimeOffset.FromUnixTimeSeconds(1111111109 + 30)).Succeeded, Is.True);

    [Test]
    public void Authenticator_RefusesACodeFromTwoStepsAgo()
        => Assert.That(Authenticator().Check(State(0), null, "081804", DateTimeOffset.FromUnixTimeSeconds(1111111109 + 60)).Succeeded, Is.False);

    [Test]
    public void Authenticator_NeverAcceptsTheSameCodeTwice()
    {
        var provider = Authenticator();
        var at = DateTimeOffset.FromUnixTimeSeconds(1111111109);

        var first = provider.Check(State(0), null, "081804", at);
        var replay = provider.Check(first.CredentialState, null, "081804", at);

        Assert.Multiple(() =>
        {
            Assert.That(first.Succeeded, Is.True);
            Assert.That(replay.Succeeded, Is.False);
        });
    }

    [TestCase("")]
    [TestCase("12345")]
    [TestCase("abcdef")]
    [TestCase("0818041")]
    public void Authenticator_RefusesMalformedCodes(string code)
        => Assert.That(Authenticator().Check(State(0), null, code, DateTimeOffset.FromUnixTimeSeconds(1111111109)).Succeeded, Is.False);

    [Test]
    public void Authenticator_RefusesWithoutReadableState()
        => Assert.That(Authenticator().Check(new ProtectedState("garbage"), null, "081804", DateTimeOffset.FromUnixTimeSeconds(1111111109)).Succeeded, Is.False);

    [TestCase("abcde-23456", "ABCDE23456")]
    [TestCase(" 123 456 ", "123456")]
    [TestCase(null, "")]
    public void OneTimeCodes_IgnoreSpacesDashesAndCase(string? typed, string normalized)
        => Assert.That(OneTimeCodes.Normalize(typed), Is.EqualTo(normalized));

    [Test]
    public void OneTimeCodes_NeverMatchAnEmptyCode()
        => Assert.That(OneTimeCodes.Matches("", " - "), Is.False);

    private static AuthenticatorProvider Authenticator() => new(new PlainSecretProtector());

    private static ProtectedState State(long lastTimeStep)
        => new PlainSecretProtector().Protect(JsonSerializer.Serialize(new { Secret = RfcSecret, LastTimeStep = lastTimeStep }));
}
