using MediatR;

using Vaultly.Core;
using Vaultly.Identity.Api.Contracts;
using Vaultly.Identity.Api.Http;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Features.Registrations.CompleteRegistration;
using Vaultly.Identity.Application.Features.Registrations.GetRegistration;
using Vaultly.Identity.Application.Features.Registrations.StartRegistration;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Api.Endpoints;

/// <summary>
/// Creating an account with email and password for the login UI: the email gets a link, the link's page sets the
/// name and password, which signs the new account in to the sign-in it started from.
/// </summary>
public static class RegistrationEndpoints
{
    public static IEndpointRouteBuilder MapRegistrationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/authorization-requests/{id:guid}/registration", StartAsync)
            .AddEndpointFilter(CsrfHeaderFilter.Require)
            .RequireRateLimiting(PasswordEndpoints.RateLimitPolicy);

        var registrations = app.MapGroup("/api/registrations")
            .AddEndpointFilter(CsrfHeaderFilter.Require)
            .RequireRateLimiting(PasswordEndpoints.RateLimitPolicy);

        registrations.MapPost("/lookup", LookUpAsync);
        registrations.MapPost("/completion", CompleteAsync);
        return app;
    }

    /// <summary>Answers 202 whether or not an account has this email, so the answer reveals nothing.</summary>
    internal static async Task<IResult> StartAsync(Guid id, StartRegistrationRequest body, HttpContext context, ISender sender)
    {
        try
        {
            await sender.Send(
                new StartRegistrationCommand(id, body.Email ?? string.Empty, body.CaptchaToken, context.Connection.RemoteIpAddress?.ToString()),
                context.RequestAborted);
            return Results.Accepted();
        }
        catch (PasswordSignInException ex) when (ex.Failure == PasswordSignInFailure.CaptchaFailed)
        {
            return Error(ApiError.CaptchaFailed);
        }
        catch (Exception ex) when (ex is AuthorizationRequestExpiredException or AuthorizationRequestCompletedException or AuthorizationRequestNotFoundException)
        {
            return Error(ApiError.RequestExpired);
        }
        catch (InvalidValueException)
        {
            return Error(ApiError.InvalidInput);
        }
        catch (InvalidOperationException)
        {
            return SignInMethodDisabled();
        }
    }

    /// <summary>The email a registration link is for, shown on the page that finishes it.</summary>
    internal static async Task<IResult> LookUpAsync(RegistrationTokenRequest body, HttpContext context, ISender sender)
        => await sender.Send(new GetRegistrationQuery(body.Token ?? string.Empty), context.RequestAborted) is { } registration
            ? Results.Ok(new { email = registration.Email })
            : Error(ApiError.RegistrationLinkInvalid);

    /// <summary>
    /// Answers <c>{ redirectUrl }</c> with the SSO cookie, or <c>{ redirectUrl: null }</c> when the sign-in the
    /// registration started from is over and the user signs in again from the app.
    /// </summary>
    internal static async Task<IResult> CompleteAsync(CompleteRegistrationRequest body, HttpContext context, ISender sender)
    {
        try
        {
            var completed = await sender.Send(
                new CompleteRegistrationCommand(
                    body.Token ?? string.Empty,
                    body.Name ?? string.Empty,
                    body.Password ?? string.Empty,
                    context.Request.Headers.UserAgent.ToString(),
                    context.Connection.RemoteIpAddress?.ToString(),
                    DeviceCookie.Read(context.Request)),
                context.RequestAborted);
            var redirectUrl = completed.SignIn is { } signIn ? SignedIn.Write(context.Response, signIn) : null;
            return Results.Ok(new { redirectUrl });
        }
        catch (RegistrationLinkInvalidException)
        {
            return Error(ApiError.RegistrationLinkInvalid);
        }
        catch (WeakPasswordException)
        {
            return Error(ApiError.WeakPassword);
        }
        catch (InvalidValueException)
        {
            return Error(ApiError.InvalidInput);
        }
        catch (InvalidOperationException)
        {
            return SignInMethodDisabled();
        }
    }

    private static IResult Error(ApiError error) => Results.BadRequest(new ApiErrorResponse(error));

    private static IResult SignInMethodDisabled()
        => Results.Json(new ApiErrorResponse(ApiError.SignInMethodDisabled), statusCode: StatusCodes.Status403Forbidden);

    /// <summary>Body of <c>…/registration</c>; <see cref="CaptchaToken"/> comes from the login UI's CAPTCHA widget.</summary>
    public sealed record StartRegistrationRequest(string? Email, string? CaptchaToken)
    {
        public override string ToString() => nameof(StartRegistrationRequest);
    }

    /// <summary>Body of <c>/api/registrations/lookup</c>.</summary>
    public sealed record RegistrationTokenRequest(string? Token)
    {
        public override string ToString() => nameof(RegistrationTokenRequest);
    }

    /// <summary>Body of <c>/api/registrations/completion</c>.</summary>
    public sealed record CompleteRegistrationRequest(string? Token, string? Name, string? Password)
    {
        public override string ToString() => nameof(CompleteRegistrationRequest);
    }
}
