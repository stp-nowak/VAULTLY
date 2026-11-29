using System.Security.Claims;

using MediatR;

using Microsoft.AspNetCore.Http;

using Moq;

using NUnit.Framework;

using Vaultly.Identity.Api.Endpoints;
using Vaultly.Identity.ApiContracts;
using Vaultly.Identity.Application.Features.TwoFactorSettings;
using Vaultly.Identity.Application.Features.TwoFactorSettings.DisableTwoFactorMethod;
using Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;
using Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorSetup;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;
using Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;
using Vaultly.Identity.PublicTypes;

using PromptKind = Vaultly.Identity.Application.TwoFactor.TwoFactorPromptKind;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class TwoFactorSettingsEndpointsTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid SessionId = Guid.NewGuid();

    private Mock<ISender> _sender = null!;

    [SetUp]
    public void SetUp() => _sender = new Mock<ISender>();

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(new TwoFactorCodeRejectedException(), TwoFactorSettingsError.InvalidCode);
        yield return new TestCaseData(new TwoFactorSetupExpiredException(), TwoFactorSettingsError.Expired);
        yield return new TestCaseData(new TwoFactorConfirmationExpiredException(), TwoFactorSettingsError.Expired);
        yield return new TestCaseData(new TwoFactorConfirmationLockedException(DateTimeOffset.UtcNow), TwoFactorSettingsError.TooManyAttempts);
        yield return new TestCaseData(new TwoFactorResendTooSoonException(DateTimeOffset.UtcNow), TwoFactorSettingsError.ResendTooSoon);
        yield return new TestCaseData(new TwoFactorMethodNotEnabledException(TwoFactorMethod.Email), TwoFactorSettingsError.MethodNotEnabled);
        yield return new TestCaseData(new TwoFactorNotEnabledException(), TwoFactorSettingsError.MethodNotEnabled);
        yield return new TestCaseData(new TwoFactorMethodAlreadyEnabledException(TwoFactorMethod.Email), TwoFactorSettingsError.MethodAlreadyEnabled);
    }

    [TestCaseSource(nameof(Refusals))]
    public async Task Disable_TurnsRefusalsIntoErrorCodes(Exception refusal, TwoFactorSettingsError error)
    {
        _sender.Setup(x => x.Send(It.IsAny<DisableTwoFactorMethodCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(refusal);

        var result = await TwoFactorSettingsEndpoints.DisableAsync("email", new AccountChangeRequest("123456", false), SignedIn(), _sender.Object);

        Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(400));
            Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(new TwoFactorSettingsErrorResponse(error)));
        });
    }

    [Test]
    public async Task Disable_PassesTheUserSessionMethodAndCode()
    {
        var result = await TwoFactorSettingsEndpoints.DisableAsync("authenticator", new AccountChangeRequest("abcde-23456", true), SignedIn(), _sender.Object);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(204));
        _sender.Verify(x => x.Send(
            new DisableTwoFactorMethodCommand(UserId, SessionId, TwoFactorMethod.Authenticator, new AccountChangeCode("abcde-23456", true)),
            It.IsAny<CancellationToken>()));
    }

    [Test]
    public async Task UnknownMethod_IsInvalidInput()
    {
        var result = await TwoFactorSettingsEndpoints.StartSetupAsync("sms", restart: false, SignedIn(), _sender.Object);

        Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(new TwoFactorSettingsErrorResponse(TwoFactorSettingsError.InvalidInput)));
        _sender.VerifyNoOtherCalls();
    }

    [Test]
    public async Task WithoutSessionClaims_IsUnauthorized()
    {
        var result = await TwoFactorSettingsEndpoints.GetStatusAsync(new DefaultHttpContext(), _sender.Object);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(401));
    }

    [Test]
    public async Task ForAUserWhoNoLongerExists_IsUnauthorized()
    {
        _sender.Setup(x => x.Send(It.IsAny<GetTwoFactorStatusQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SignedInUserNotFoundException());

        var result = await TwoFactorSettingsEndpoints.GetStatusAsync(SignedIn(), _sender.Object);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(401));
    }

    [Test]
    public async Task GetStatus_SpellsMethodsWithTheirWireNames()
    {
        _sender.Setup(x => x.Send(new GetTwoFactorStatusQuery(UserId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TwoFactorStatusDto([TwoFactorMethod.Authenticator, TwoFactorMethod.Email], [TwoFactorMethod.Authenticator, TwoFactorMethod.Email], TwoFactorMethod.Email, 4, TwoFactorMethod.Authenticator));

        var result = await TwoFactorSettingsEndpoints.GetStatusAsync(SignedIn(), _sender.Object);
        var status = (TwoFactorStatusResponse)((IValueHttpResult)result).Value!;

        Assert.Multiple(() =>
        {
            Assert.That(status.AvailableMethods, Is.EqualTo(new[] { "authenticator", "email" }));
            Assert.That(status.EnabledMethods, Is.EqualTo(new[] { "authenticator", "email" }));
            Assert.That(status.DefaultMethod, Is.EqualTo("email"));
            Assert.That(status.RecoveryCodesMethod, Is.EqualTo("authenticator"));
        });
    }

    [Test]
    public async Task StartSetup_ReturnsThePromptAsTheContract()
    {
        _sender.Setup(x => x.Send(new StartTwoFactorSetupCommand(UserId, TwoFactorMethod.Authenticator, false), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TwoFactorSetupDto(TwoFactorPrompt.ScanQrCode("otpauth://totp/x", "KEY"), null));

        var result = await TwoFactorSettingsEndpoints.StartSetupAsync("authenticator", restart: false, SignedIn(), _sender.Object);

        Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(new TwoFactorSetupResponse(
            new TwoFactorPromptResponse(ApiContracts.TwoFactorPromptKind.ScanQrCode, null, "otpauth://totp/x", "KEY"), null)));
    }

    [Test]
    public void EveryPromptKind_HasAContract()
    {
        foreach (var kind in Enum.GetValues<PromptKind>())
        {
            Assert.DoesNotThrow(() => TwoFactorSettingsEndpoints.ToResponse(new TwoFactorPrompt(kind)), kind.ToString());
        }
    }

    private static DefaultHttpContext SignedIn()
        => new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(IdentityClaims.UserId, UserId.ToString()), new Claim(IdentityClaims.SessionId, SessionId.ToString())], "Bearer")),
        };
}
