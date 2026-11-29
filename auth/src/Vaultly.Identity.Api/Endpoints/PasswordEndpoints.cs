using System.Threading.RateLimiting;

using MediatR;

using Vaultly.Core;
using Vaultly.Identity.Api.Contracts;
using Vaultly.Identity.Api.Http;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Features.Passwords.CancelPasswordReset;
using Vaultly.Identity.Application.Features.Passwords.RegisterWithPassword;
using Vaultly.Identity.Application.Features.Passwords.RequestPasswordReset;
using Vaultly.Identity.Application.Features.Passwords.ResetPassword;
using Vaultly.Identity.Application.Features.Passwords.SignInWithPassword;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.PasswordResets;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Api.Endpoints;

/// <summary>
/// Email and password sign-in and registration for the login UI. Both continue a pending authorization request; on
/// success they set the SSO cookie and return where the browser goes next. Also the password reset by emailed link.
/// </summary>
public static class PasswordEndpoints
{
    public const string RateLimitPolicy = "password";

    /// <summary>Attempts per client address per minute, on top of the per-account lockout.</summary>
    public const int AttemptsPerMinute = 20;

    public static IServiceCollection AddPasswordRateLimiting(this IServiceCollection services)
        => services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = AttemptsPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });

    /// <summary>
    /// Maps <c>POST /api/authorization-requests/{id}/password-sign-in</c> and <c>…/registration</c>. A sign-in that
    /// needs a two-factor step answers <c>{ "twoFactorRequired": true }</c> with the challenge cookie instead.
    /// </summary>
    public static IEndpointRouteBuilder MapPasswordEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/authorization-requests/{id:guid}")
            .AddEndpointFilter(CsrfHeaderFilter.Require)
            .RequireRateLimiting(RateLimitPolicy);

        api.MapPost("/password-sign-in", SignInAsync);
        api.MapPost("/registration", RegisterAsync);

        var reset = app.MapGroup("/api/password-reset")
            .AddEndpointFilter(CsrfHeaderFilter.Require)
            .RequireRateLimiting(RateLimitPolicy);

        reset.MapPost("/requests", RequestResetAsync);
        reset.MapPost("", ResetAsync);
        reset.MapPost("/cancellation", CancelResetAsync);
        return app;
    }

    /// <summary>Answers 202 whether or not an account has this email, so the answer reveals nothing.</summary>
    internal static async Task<IResult> RequestResetAsync(PasswordResetRequest body, HttpContext context, ISender sender)
    {
        var authorizationRequestId = Guid.TryParse(body.Request, out var id) ? id : (Guid?)null;
        try
        {
            await sender.Send(new RequestPasswordResetCommand(body.Email ?? string.Empty, authorizationRequestId), context.RequestAborted);
            return Results.Accepted();
        }
        catch (InvalidValueException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.InvalidInput));
        }
        catch (InvalidOperationException)
        {
            return SignInMethodDisabled();
        }
    }

    internal static async Task<IResult> ResetAsync(NewPasswordRequest body, HttpContext context, ISender sender)
    {
        try
        {
            await sender.Send(new ResetPasswordCommand(body.Token ?? string.Empty, body.Password ?? string.Empty), context.RequestAborted);
            return Results.NoContent();
        }
        catch (WeakPasswordException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.WeakPassword));
        }
        catch (PasswordResetLinkInvalidException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.ResetLinkInvalid));
        }
        catch (InvalidOperationException)
        {
            return SignInMethodDisabled();
        }
    }

    /// <summary>Answers 204 for any token, so it cannot be used to probe which links exist.</summary>
    internal static async Task<IResult> CancelResetAsync(PasswordResetCancellationRequest body, HttpContext context, ISender sender)
    {
        await sender.Send(new CancelPasswordResetCommand(body.Token ?? string.Empty), context.RequestAborted);
        return Results.NoContent();
    }

    private static IResult SignInMethodDisabled()
        => Results.Json(new ApiErrorResponse(ApiError.SignInMethodDisabled), statusCode: StatusCodes.Status403Forbidden);

    internal static Task<IResult> SignInAsync(Guid id, PasswordSignInRequest body, HttpContext context, ISender sender)
        => SignInBrowserAsync(context, () => sender.Send(
            new SignInWithPasswordCommand(
                id, body.Email ?? string.Empty, body.Password ?? string.Empty, UserAgent(context), IpAddress(context), DeviceCookie.Read(context.Request)),
            context.RequestAborted));

    internal static Task<IResult> RegisterAsync(Guid id, RegistrationRequest body, HttpContext context, ISender sender)
        => SignInBrowserAsync(context, async () => new SignInCompleted(await sender.Send(
            new RegisterWithPasswordCommand(
                id,
                body.Name ?? string.Empty,
                body.Email ?? string.Empty,
                body.Password ?? string.Empty,
                body.CaptchaToken,
                UserAgent(context),
                IpAddress(context),
                DeviceCookie.Read(context.Request)),
            context.RequestAborted)));

    private static async Task<IResult> SignInBrowserAsync(HttpContext context, Func<Task<SignInResult>> signIn)
    {
        try
        {
            switch (await signIn())
            {
                case TwoFactorRequired challenge:
                    TwoFactorChallengeCookie.Set(context.Response, challenge.ChallengeToken, challenge.ExpiresAt);
                    return Results.Ok(new { twoFactorRequired = true });
                case SignInCompleted { Result: var result }:
                    return Results.Ok(new { redirectUrl = SignedIn.Write(context.Response, result) });
                default:
                    throw new InvalidOperationException("Unknown sign-in result.");
            }
        }
        catch (PasswordSignInException ex) when (ex.Failure == PasswordSignInFailure.EmailTaken)
        {
            return Results.Conflict(new ApiErrorResponse(ApiError.EmailTaken));
        }
        catch (PasswordSignInException ex) when (ex.Failure == PasswordSignInFailure.CaptchaFailed)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.CaptchaFailed));
        }
        catch (PasswordSignInException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.InvalidCredentials));
        }
        catch (WeakPasswordException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.WeakPassword));
        }
        catch (Exception ex) when (ex is AuthorizationRequestExpiredException or AuthorizationRequestCompletedException or AuthorizationRequestNotFoundException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.RequestExpired));
        }
        catch (InvalidValueException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.InvalidInput));
        }
        catch (InvalidOperationException)
        {
            return SignInMethodDisabled();
        }
    }

    private static string UserAgent(HttpContext context) => context.Request.Headers.UserAgent.ToString();

    private static string? IpAddress(HttpContext context) => context.Connection.RemoteIpAddress?.ToString();

    /// <summary>Body of <c>…/password-sign-in</c>.</summary>
    public sealed record PasswordSignInRequest(string? Email, string? Password);

    /// <summary>Body of <c>…/registration</c>; <see cref="CaptchaToken"/> comes from the login UI's CAPTCHA widget.</summary>
    public sealed record RegistrationRequest(string? Name, string? Email, string? Password, string? CaptchaToken)
    {
        public override string ToString() => nameof(RegistrationRequest);
    }

    /// <summary>Body of <c>/api/password-reset/requests</c>; <see cref="Request"/> is the sign-in to return to.</summary>
    public sealed record PasswordResetRequest(string? Email, string? Request);

    /// <summary>Body of <c>/api/password-reset</c>.</summary>
    public sealed record NewPasswordRequest(string? Token, string? Password)
    {
        public override string ToString() => nameof(NewPasswordRequest);
    }

    /// <summary>Body of <c>/api/password-reset/cancellation</c>.</summary>
    public sealed record PasswordResetCancellationRequest(string? Token)
    {
        public override string ToString() => nameof(PasswordResetCancellationRequest);
    }
}
