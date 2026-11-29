using MediatR;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using NUnit.Framework;

using Vaultly.Core;
using Vaultly.Identity.Api.Contracts;
using Vaultly.Identity.Api.Endpoints;
using Vaultly.Identity.Api.Http;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Features.Passwords.CancelPasswordReset;
using Vaultly.Identity.Application.Features.Passwords.RegisterWithPassword;
using Vaultly.Identity.Application.Features.Passwords.RequestPasswordReset;
using Vaultly.Identity.Application.Features.Passwords.ResetPassword;
using Vaultly.Identity.Application.Features.Passwords.SignInWithPassword;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.PasswordResets;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class PasswordEndpointsTests
{
    private static readonly AuthCallbackResult SignedIn = new("https://app.test/callback?code=c&state=s", "sso-token", DateTimeOffset.UtcNow.AddHours(1));

    private Mock<ISender> _sender = null!;

    [SetUp]
    public void SetUp() => _sender = new Mock<ISender>();

    [Test]
    public async Task SignIn_OnSuccess_SetsTheSsoCookieAndReturnsWhereToGo()
    {
        _sender.Setup(x => x.Send(It.IsAny<SignInWithPasswordCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(new SignInCompleted(SignedIn));
        var httpContext = CreateHttpContext();

        var result = await PasswordEndpoints.SignInAsync(Guid.NewGuid(), new PasswordEndpoints.PasswordSignInRequest("ada@example.com", "pw"), httpContext, _sender.Object);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<IStatusCodeHttpResult>().And.Property(nameof(IStatusCodeHttpResult.StatusCode)).EqualTo(200));
            Assert.That(httpContext.Response.Headers.SetCookie.ToString(), Does.StartWith($"{SsoCookie.Name}=sso-token"));
        });
    }

    [Test]
    public async Task SignIn_PassesTheClientDetailsAndMissingFieldsAsEmpty()
    {
        var id = Guid.NewGuid();
        var httpContext = CreateHttpContext();
        httpContext.Request.Headers.UserAgent = "browser";
        _sender.Setup(x => x.Send(It.IsAny<SignInWithPasswordCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(new SignInCompleted(SignedIn));

        await PasswordEndpoints.SignInAsync(id, new PasswordEndpoints.PasswordSignInRequest(null, null), httpContext, _sender.Object);

        _sender.Verify(x => x.Send(new SignInWithPasswordCommand(id, "", "", "browser", null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task SignIn_SendsTheDeviceCookieAndRenewsIt()
    {
        var id = Guid.NewGuid();
        var httpContext = CreateHttpContext();
        httpContext.Request.Headers.Cookie = $"{DeviceCookie.Name}=known-device";
        _sender.Setup(x => x.Send(It.IsAny<SignInWithPasswordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SignInCompleted(SignedIn with { DeviceToken = "known-device" }));

        await PasswordEndpoints.SignInAsync(id, new PasswordEndpoints.PasswordSignInRequest("ada@example.com", "pw"), httpContext, _sender.Object);

        var cookies = httpContext.Response.Headers.SetCookie.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(cookies, Does.Contain($"{DeviceCookie.Name}=known-device"));
            Assert.That(cookies, Does.Contain("path=/api/authorization-requests").IgnoreCase);
            Assert.That(cookies, Does.Contain("httponly").IgnoreCase);
            Assert.That(cookies, Does.Contain("samesite=strict").IgnoreCase);
        });
        _sender.Verify(
            x => x.Send(It.Is<SignInWithPasswordCommand>(c => c.DeviceToken == "known-device"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task SignIn_WithoutADeviceToken_SetsNoDeviceCookie()
    {
        _sender.Setup(x => x.Send(It.IsAny<SignInWithPasswordCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(new SignInCompleted(SignedIn));
        var httpContext = CreateHttpContext();

        await PasswordEndpoints.SignInAsync(Guid.NewGuid(), new PasswordEndpoints.PasswordSignInRequest("ada@example.com", "pw"), httpContext, _sender.Object);

        Assert.That(httpContext.Response.Headers.SetCookie.ToString(), Does.Not.Contain(DeviceCookie.Name));
    }

    private static IEnumerable<TestCaseData> Failures()
    {
        yield return new TestCaseData(PasswordSignInException.WrongCredentials(), 400, ApiError.InvalidCredentials);
        yield return new TestCaseData(PasswordSignInException.EmailAlreadyUsed(), 409, ApiError.EmailTaken);
        yield return new TestCaseData(PasswordSignInException.CaptchaNotSolved(), 400, ApiError.CaptchaFailed);
        yield return new TestCaseData(new WeakPasswordException(), 400, ApiError.WeakPassword);
        yield return new TestCaseData(new AuthorizationRequestExpiredException(), 400, ApiError.RequestExpired);
        yield return new TestCaseData(new InvalidValueException("Email is invalid."), 400, ApiError.InvalidInput);
        yield return new TestCaseData(new InvalidOperationException("Sign-in method is disabled."), 403, ApiError.SignInMethodDisabled);
    }

    [TestCaseSource(nameof(Failures))]
    public async Task Register_MapsFailuresToCodesTheLoginUiUnderstands(Exception failure, int status, ApiError error)
    {
        _sender.Setup(x => x.Send(It.IsAny<RegisterWithPasswordCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        var httpContext = CreateHttpContext();

        var result = await PasswordEndpoints.RegisterAsync(
            Guid.NewGuid(), new PasswordEndpoints.RegistrationRequest("Ada", "ada@example.com", "pw", "captcha-token"), httpContext, _sender.Object);

        Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(status));
            Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(new ApiErrorResponse(error)));
            Assert.That(httpContext.Response.Headers.SetCookie.ToString(), Is.Empty);
        });
    }

    [Test]
    public async Task Register_PassesTheCaptchaTokenOn()
    {
        RegisterWithPasswordCommand? sent = null;
        _sender.Setup(x => x.Send(It.IsAny<RegisterWithPasswordCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<AuthCallbackResult>, CancellationToken>((command, _) => sent = (RegisterWithPasswordCommand)command)
            .ThrowsAsync(PasswordSignInException.CaptchaNotSolved());

        await PasswordEndpoints.RegisterAsync(
            Guid.NewGuid(), new PasswordEndpoints.RegistrationRequest("Ada", "ada@example.com", "pw", "captcha-token"), CreateHttpContext(), _sender.Object);

        Assert.That(sent!.CaptchaToken, Is.EqualTo("captcha-token"));
    }

    [Test]
    public async Task RequestReset_AnswersAcceptedAndPassesTheSignInToReturnTo()
    {
        var requestId = Guid.NewGuid();

        var result = await PasswordEndpoints.RequestResetAsync(
            new PasswordEndpoints.PasswordResetRequest("ada@example.com", requestId.ToString()), CreateHttpContext(), _sender.Object);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(202));
        _sender.Verify(x => x.Send(new RequestPasswordResetCommand("ada@example.com", requestId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task RequestReset_IgnoresASignInIdThatIsNotOne()
    {
        await PasswordEndpoints.RequestResetAsync(new PasswordEndpoints.PasswordResetRequest(null, "8e10"), CreateHttpContext(), _sender.Object);

        _sender.Verify(x => x.Send(new RequestPasswordResetCommand("", null), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static IEnumerable<TestCaseData> RequestResetFailures()
    {
        yield return new TestCaseData(new InvalidValueException("Email is invalid."), 400, ApiError.InvalidInput);
        yield return new TestCaseData(new InvalidOperationException("Sign-in method is disabled."), 403, ApiError.SignInMethodDisabled);
    }

    [TestCaseSource(nameof(RequestResetFailures))]
    public async Task RequestReset_MapsFailuresToCodesTheLoginUiUnderstands(Exception failure, int status, ApiError error)
    {
        _sender.Setup(x => x.Send(It.IsAny<RequestPasswordResetCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        var result = await PasswordEndpoints.RequestResetAsync(
            new PasswordEndpoints.PasswordResetRequest("ada@example.com", null), CreateHttpContext(), _sender.Object);

        AssertError(result, status, error);
    }

    [Test]
    public async Task Reset_OnSuccess_AnswersNoContent()
    {
        var result = await PasswordEndpoints.ResetAsync(new PasswordEndpoints.NewPasswordRequest("token", "pw"), CreateHttpContext(), _sender.Object);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(204));
        _sender.Verify(x => x.Send(new ResetPasswordCommand("token", "pw"), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static IEnumerable<TestCaseData> ResetFailures()
    {
        yield return new TestCaseData(new PasswordResetLinkInvalidException(), 400, ApiError.ResetLinkInvalid);
        yield return new TestCaseData(new WeakPasswordException(), 400, ApiError.WeakPassword);
        yield return new TestCaseData(new InvalidOperationException("Sign-in method is disabled."), 403, ApiError.SignInMethodDisabled);
    }

    [TestCaseSource(nameof(ResetFailures))]
    public async Task Reset_MapsFailuresToCodesTheLoginUiUnderstands(Exception failure, int status, ApiError error)
    {
        _sender.Setup(x => x.Send(It.IsAny<ResetPasswordCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        var result = await PasswordEndpoints.ResetAsync(new PasswordEndpoints.NewPasswordRequest("token", "pw"), CreateHttpContext(), _sender.Object);

        AssertError(result, status, error);
    }

    [Test]
    public async Task CancelReset_AnswersNoContent()
    {
        var result = await PasswordEndpoints.CancelResetAsync(
            new PasswordEndpoints.PasswordResetCancellationRequest(null), CreateHttpContext(), _sender.Object);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(204));
        _sender.Verify(x => x.Send(new CancelPasswordResetCommand(""), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static void AssertError(IResult result, int status, ApiError error)
        => Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(status));
            Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(new ApiErrorResponse(error)));
        });

    private DefaultHttpContext CreateHttpContext()
        => new() { RequestServices = new ServiceCollection().AddSingleton(_sender.Object).BuildServiceProvider() };
}
