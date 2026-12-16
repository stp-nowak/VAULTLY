using System.Text.Json;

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
using Vaultly.Identity.Application.Features.Registrations.CompleteRegistration;
using Vaultly.Identity.Application.Features.Registrations.GetRegistration;
using Vaultly.Identity.Application.Features.Registrations.StartRegistration;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class RegistrationEndpointsTests
{
    private static readonly AuthCallbackResult SignedIn = new("https://app.test/callback?code=c&state=s", "sso-token", DateTimeOffset.UtcNow.AddHours(1));

    private Mock<ISender> _sender = null!;

    [SetUp]
    public void SetUp() => _sender = new Mock<ISender>();

    [Test]
    public async Task Start_AnswersAcceptedAndPassesTheCaptchaOn()
    {
        var id = Guid.NewGuid();

        var result = await RegistrationEndpoints.StartAsync(
            id, new RegistrationEndpoints.StartRegistrationRequest("ada@example.com", "captcha-token"), CreateHttpContext(), _sender.Object);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(202));
        _sender.Verify(x => x.Send(new StartRegistrationCommand(id, "ada@example.com", "captcha-token", null), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static IEnumerable<TestCaseData> StartFailures()
    {
        yield return new TestCaseData(PasswordSignInException.CaptchaNotSolved(), 400, ApiError.CaptchaFailed);
        yield return new TestCaseData(new AuthorizationRequestExpiredException(), 400, ApiError.RequestExpired);
        yield return new TestCaseData(new AuthorizationRequestNotFoundException(), 400, ApiError.RequestExpired);
        yield return new TestCaseData(new InvalidValueException("Email is invalid."), 400, ApiError.InvalidInput);
        yield return new TestCaseData(new InvalidOperationException("Sign-in method is disabled."), 403, ApiError.SignInMethodDisabled);
    }

    [TestCaseSource(nameof(StartFailures))]
    public async Task Start_MapsFailuresToCodesTheLoginUiUnderstands(Exception failure, int status, ApiError error)
    {
        _sender.Setup(x => x.Send(It.IsAny<StartRegistrationCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        var result = await RegistrationEndpoints.StartAsync(
            Guid.NewGuid(), new RegistrationEndpoints.StartRegistrationRequest("ada@example.com", "captcha-token"), CreateHttpContext(), _sender.Object);

        AssertError(result, status, error);
    }

    [Test]
    public async Task LookUp_ReturnsTheEmailOfAPendingLink()
    {
        _sender.Setup(x => x.Send(new GetRegistrationQuery("token"), It.IsAny<CancellationToken>())).ReturnsAsync(new RegistrationDto("ada@example.com"));

        var result = await RegistrationEndpoints.LookUpAsync(new RegistrationEndpoints.RegistrationTokenRequest("token"), CreateHttpContext(), _sender.Object);

        Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(200));
            Assert.That(Json(result), Is.EqualTo("""{"email":"ada@example.com"}"""));
        });
    }

    [Test]
    public async Task LookUp_ForALinkThatNoLongerWorks_AnswersLinkInvalid()
    {
        var result = await RegistrationEndpoints.LookUpAsync(new RegistrationEndpoints.RegistrationTokenRequest(null), CreateHttpContext(), _sender.Object);

        AssertError(result, 400, ApiError.RegistrationLinkInvalid);
    }

    [Test]
    public async Task Complete_WhenSignedIn_SetsTheSsoCookieAndReturnsWhereToGo()
    {
        var httpContext = CreateHttpContext();
        httpContext.Request.Headers.UserAgent = "browser";
        _sender.Setup(x => x.Send(new CompleteRegistrationCommand("token", "Ada", "pw", "browser", null, null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletedRegistration(SignedIn));

        var result = await RegistrationEndpoints.CompleteAsync(new RegistrationEndpoints.CompleteRegistrationRequest("token", "Ada", "pw"), httpContext, _sender.Object);

        Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(200));
            Assert.That(RedirectUrl(result), Is.EqualTo(SignedIn.RedirectUrl));
            Assert.That(httpContext.Response.Headers.SetCookie.ToString(), Does.StartWith($"{SsoCookie.Name}=sso-token"));
        });
    }

    [Test]
    public async Task Complete_AfterTheSignInEnded_ReturnsNoRedirectAndNoCookie()
    {
        var httpContext = CreateHttpContext();
        _sender.Setup(x => x.Send(It.IsAny<CompleteRegistrationCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(new CompletedRegistration(null));

        var result = await RegistrationEndpoints.CompleteAsync(new RegistrationEndpoints.CompleteRegistrationRequest("token", "Ada", "pw"), httpContext, _sender.Object);

        Assert.Multiple(() =>
        {
            Assert.That(RedirectUrl(result), Is.Null);
            Assert.That(httpContext.Response.Headers.SetCookie.ToString(), Is.Empty);
        });
    }

    private static IEnumerable<TestCaseData> CompleteFailures()
    {
        yield return new TestCaseData(new RegistrationLinkInvalidException(), 400, ApiError.RegistrationLinkInvalid);
        yield return new TestCaseData(new WeakPasswordException(), 400, ApiError.WeakPassword);
        yield return new TestCaseData(new InvalidValueException("Name is invalid."), 400, ApiError.InvalidInput);
        yield return new TestCaseData(new InvalidOperationException("Sign-in method is disabled."), 403, ApiError.SignInMethodDisabled);
    }

    [TestCaseSource(nameof(CompleteFailures))]
    public async Task Complete_MapsFailuresToCodesTheLoginUiUnderstands(Exception failure, int status, ApiError error)
    {
        _sender.Setup(x => x.Send(It.IsAny<CompleteRegistrationCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        var httpContext = CreateHttpContext();

        var result = await RegistrationEndpoints.CompleteAsync(new RegistrationEndpoints.CompleteRegistrationRequest("token", "Ada", "pw"), httpContext, _sender.Object);

        AssertError(result, status, error);
        Assert.That(httpContext.Response.Headers.SetCookie.ToString(), Is.Empty);
    }

    private static string Json(IResult result) => JsonSerializer.Serialize(((IValueHttpResult)result).Value, JsonSerializerOptions.Web);

    private static string? RedirectUrl(IResult result) => JsonDocument.Parse(Json(result)).RootElement.GetProperty("redirectUrl").GetString();

    private static void AssertError(IResult result, int status, ApiError error)
        => Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(status));
            Assert.That(((IValueHttpResult)result).Value, Is.EqualTo(new ApiErrorResponse(error)));
        });

    private DefaultHttpContext CreateHttpContext()
        => new() { RequestServices = new ServiceCollection().AddSingleton(_sender.Object).BuildServiceProvider() };
}
