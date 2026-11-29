using MediatR;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using NUnit.Framework;

using Vaultly.Identity.Api.Contracts;
using Vaultly.Identity.Api.Endpoints;
using Vaultly.Identity.Api.Http;
using Vaultly.Identity.Application.Features.Passwords.SignInWithPassword;
using Vaultly.Identity.Application.Features.TwoFactorSignIn;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.OpenSignInChallenge;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.StartSignInStep;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.VerifySignInStep;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class TwoFactorSignInEndpointsTests
{
    private static readonly AuthCallbackResult SignedIn = new("https://app.test/callback?code=c&state=s", "sso-token", DateTimeOffset.UtcNow.AddHours(1), "device-token");

    private static readonly TwoFactorChallengeDto Challenge = new(
        [TwoFactorMethod.Authenticator, TwoFactorMethod.Email], TwoFactorMethod.Authenticator, TwoFactorMethod.Authenticator,
        TwoFactorPrompt.EnterGeneratedCode, null, true);

    private Mock<ISender> _sender = null!;

    [SetUp]
    public void SetUp() => _sender = new Mock<ISender>();

    [Test]
    public async Task PasswordSignIn_ThatNeedsASecondStep_SetsOnlyTheChallengeCookie()
    {
        _sender.Setup(x => x.Send(It.IsAny<SignInWithPasswordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TwoFactorRequired(Guid.NewGuid(), "challenge-token", DateTimeOffset.UtcNow.AddMinutes(10)));
        var httpContext = CreateHttpContext();

        var result = await PasswordEndpoints.SignInAsync(Guid.NewGuid(), new PasswordEndpoints.PasswordSignInRequest("ada@example.com", "pw"), httpContext, _sender.Object);

        var cookies = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(200));
            Assert.That(((IValueHttpResult)result).Value!.ToString(), Does.Contain("twoFactorRequired = True"));
            Assert.That(cookies, Does.StartWith($"{TwoFactorChallengeCookie.Name}=challenge-token"));
            Assert.That(cookies, Does.Contain("path=/api/authorization-requests").And.Contain("samesite=lax").And.Contain("httponly"));
            Assert.That(cookies, Does.Not.Contain(SsoCookie.Name));
        });
    }

    [Test]
    public async Task Open_PassesTheCookiesAndReturnsTheChallenge()
    {
        var id = Guid.NewGuid();
        _sender.Setup(x => x.Send(It.IsAny<OpenSignInChallengeCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OpenSignInChallengeResult(null, Challenge));
        var httpContext = CreateHttpContext();
        httpContext.Request.Headers.Cookie = $"{TwoFactorChallengeCookie.Name}=challenge-token; {DeviceCookie.Name}=device-token";

        var result = await TwoFactorSignInEndpoints.OpenAsync(id, httpContext, _sender.Object);

        Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(Challenge));
        _sender.Verify(x => x.Send(
            It.Is<OpenSignInChallengeCommand>(c => c.AuthorizationRequestId == id && c.ChallengeToken == "challenge-token" && c.DeviceToken == "device-token"),
            It.IsAny<CancellationToken>()));
    }

    [Test]
    public async Task Open_OnATrustedBrowser_SignsInAndClearsTheChallengeCookie()
    {
        _sender.Setup(x => x.Send(It.IsAny<OpenSignInChallengeCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OpenSignInChallengeResult(SignedIn, null));
        var httpContext = CreateHttpContext();

        var result = await TwoFactorSignInEndpoints.OpenAsync(Guid.NewGuid(), httpContext, _sender.Object);

        AssertSignedIn(result, httpContext);
    }

    [Test]
    public async Task Verify_SignsInWithEveryCookie()
    {
        _sender.Setup(x => x.Send(It.IsAny<VerifySignInStepCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(SignedIn);
        var httpContext = CreateHttpContext();

        var result = await TwoFactorSignInEndpoints.VerifyAsync(
            Guid.NewGuid(), new TwoFactorSignInEndpoints.TwoFactorCodeRequest("123456", TrustDevice: true), httpContext, _sender.Object);

        AssertSignedIn(result, httpContext);
        _sender.Verify(x => x.Send(It.Is<VerifySignInStepCommand>(c => c.Code == "123456" && c.TrustDevice), It.IsAny<CancellationToken>()));
    }

    [Test]
    public async Task StartStep_WithAnUnknownMethod_IsRefusedWithoutACall()
    {
        var result = await TwoFactorSignInEndpoints.StartStepAsync(Guid.NewGuid(), "carrier_pigeon", resend: false, CreateHttpContext(), _sender.Object);

        AssertError(result, ApiError.InvalidInput);
        _sender.VerifyNoOtherCalls();
    }

    [Test]
    public async Task StartStep_ReadsTheMethodsWireName()
    {
        _sender.Setup(x => x.Send(It.IsAny<StartSignInStepCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Challenge);

        await TwoFactorSignInEndpoints.StartStepAsync(Guid.NewGuid(), "email", resend: true, CreateHttpContext(), _sender.Object);

        _sender.Verify(x => x.Send(It.Is<StartSignInStepCommand>(c => c.Method == TwoFactorMethod.Email && c.Resend), It.IsAny<CancellationToken>()));
    }

    private static IEnumerable<TestCaseData> Failures()
    {
        yield return new TestCaseData(new TwoFactorCodeRejectedException(), ApiError.InvalidCode, false);
        yield return new TestCaseData(new TwoFactorResendTooSoonException(DateTimeOffset.UtcNow), ApiError.ResendTooSoon, false);
        yield return new TestCaseData(new TwoFactorMethodNotEnabledException(TwoFactorMethod.Email), ApiError.TwoFactorMethodNotEnabled, false);
        yield return new TestCaseData(new TwoFactorChallengeExpiredException(), ApiError.ChallengeExpired, true);
        yield return new TestCaseData(new AuthorizationRequestExpiredException(), ApiError.RequestExpired, true);
    }

    [TestCaseSource(nameof(Failures))]
    public async Task Verify_MapsFailuresToCodesTheLoginUiUnderstands(Exception failure, ApiError error, bool clearsTheChallengeCookie)
    {
        _sender.Setup(x => x.Send(It.IsAny<VerifySignInStepCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        var httpContext = CreateHttpContext();

        var result = await TwoFactorSignInEndpoints.VerifyAsync(
            Guid.NewGuid(), new TwoFactorSignInEndpoints.TwoFactorCodeRequest("000000", false), httpContext, _sender.Object);

        Assert.Multiple(() =>
        {
            AssertError(result, error);
            Assert.That(httpContext.Response.Headers.SetCookie.ToString().Contains(TwoFactorChallengeCookie.Name), Is.EqualTo(clearsTheChallengeCookie));
            Assert.That(httpContext.Response.Headers.SetCookie.ToString(), Does.Not.Contain(SsoCookie.Name));
        });
    }

    private static void AssertSignedIn(IResult result, HttpContext httpContext)
    {
        var cookies = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(((IValueHttpResult)result).Value!.ToString(), Does.Contain(SignedIn.RedirectUrl));
            Assert.That(cookies, Does.Contain($"{SsoCookie.Name}=sso-token"));
            Assert.That(cookies, Does.Contain($"{DeviceCookie.Name}=device-token"));
            Assert.That(cookies, Does.Contain($"{TwoFactorChallengeCookie.Name}=;"));
        });
    }

    private static void AssertError(IResult result, ApiError error)
        => Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(400));
            Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(new ApiErrorResponse(error)));
        });

    private DefaultHttpContext CreateHttpContext()
        => new() { RequestServices = new ServiceCollection().AddSingleton(_sender.Object).BuildServiceProvider() };
}
