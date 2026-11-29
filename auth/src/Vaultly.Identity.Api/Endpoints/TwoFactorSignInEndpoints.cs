using MediatR;

using Vaultly.Core;
using Vaultly.Identity.Api.Contracts;
using Vaultly.Identity.Api.Http;
using Vaultly.Identity.Application.Features.TwoFactorSignIn;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.OpenSignInChallenge;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.RedeemSignInRecoveryCode;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.StartSignInStep;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.VerifySignInStep;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Api.Endpoints;

/// <summary>
/// The two-factor step of a sign-in, for the login UI. Every call needs the challenge cookie the first step set; the
/// calls that pass the step set the SSO cookie and return where the browser goes next.
/// </summary>
public static class TwoFactorSignInEndpoints
{
    /// <summary>
    /// Maps <c>POST /api/authorization-requests/{id}/two-factor</c> (open), <c>…/methods/{method}</c> (switch),
    /// <c>…/methods/{method}/resend</c>, <c>…/verify</c> and <c>…/recovery-code</c>.
    /// </summary>
    public static IEndpointRouteBuilder MapTwoFactorSignInEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/authorization-requests/{id:guid}/two-factor")
            .AddEndpointFilter(CsrfHeaderFilter.Require)
            .RequireRateLimiting(PasswordEndpoints.RateLimitPolicy);

        api.MapPost("", OpenAsync);
        api.MapPost("/methods/{method}", (Guid id, string method, HttpContext context, ISender sender)
            => StartStepAsync(id, method, resend: false, context, sender));
        api.MapPost("/methods/{method}/resend", (Guid id, string method, HttpContext context, ISender sender)
            => StartStepAsync(id, method, resend: true, context, sender));
        api.MapPost("/verify", VerifyAsync);
        api.MapPost("/recovery-code", RedeemRecoveryCodeAsync);
        return app;
    }

    internal static Task<IResult> OpenAsync(Guid id, HttpContext context, ISender sender)
        => RunAsync(context, async () =>
        {
            var result = await sender.Send(
                new OpenSignInChallengeCommand(
                    id, TwoFactorChallengeCookie.Read(context.Request), DeviceCookie.Read(context.Request), UserAgent(context), IpAddress(context)),
                context.RequestAborted);
            return result.Completed is { } completed ? SignedInResponse(context, completed) : Results.Ok(result.Challenge);
        });

    internal static Task<IResult> StartStepAsync(Guid id, string method, bool resend, HttpContext context, ISender sender)
        => RunAsync(context, async () =>
        {
            if (!WireNames.TryParse<TwoFactorMethod>(method, out var twoFactorMethod))
            {
                return Results.BadRequest(new ApiErrorResponse(ApiError.InvalidInput));
            }

            var challenge = await sender.Send(
                new StartSignInStepCommand(id, TwoFactorChallengeCookie.Read(context.Request), twoFactorMethod, resend),
                context.RequestAborted);
            return Results.Ok(challenge);
        });

    internal static Task<IResult> VerifyAsync(Guid id, TwoFactorCodeRequest body, HttpContext context, ISender sender)
        => RunAsync(context, async () => SignedInResponse(context, await sender.Send(
            new VerifySignInStepCommand(
                id,
                TwoFactorChallengeCookie.Read(context.Request),
                body.Code ?? string.Empty,
                body.TrustDevice,
                DeviceCookie.Read(context.Request),
                UserAgent(context),
                IpAddress(context)),
            context.RequestAborted)));

    internal static Task<IResult> RedeemRecoveryCodeAsync(Guid id, TwoFactorCodeRequest body, HttpContext context, ISender sender)
        => RunAsync(context, async () => SignedInResponse(context, await sender.Send(
            new RedeemSignInRecoveryCodeCommand(
                id,
                TwoFactorChallengeCookie.Read(context.Request),
                body.Code ?? string.Empty,
                body.TrustDevice,
                DeviceCookie.Read(context.Request),
                UserAgent(context),
                IpAddress(context)),
            context.RequestAborted)));

    private static IResult SignedInResponse(HttpContext context, AuthCallbackResult result)
        => Results.Ok(new { redirectUrl = SignedIn.Write(context.Response, result) });

    private static async Task<IResult> RunAsync(HttpContext context, Func<Task<IResult>> call)
    {
        try
        {
            return await call();
        }
        catch (TwoFactorCodeRejectedException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.InvalidCode));
        }
        catch (TwoFactorResendTooSoonException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.ResendTooSoon));
        }
        catch (TwoFactorMethodNotEnabledException)
        {
            return Results.BadRequest(new ApiErrorResponse(ApiError.TwoFactorMethodNotEnabled));
        }
        catch (TwoFactorChallengeExpiredException)
        {
            TwoFactorChallengeCookie.Clear(context.Response);
            return Results.BadRequest(new ApiErrorResponse(ApiError.ChallengeExpired));
        }
        catch (Exception ex) when (ex is AuthorizationRequestExpiredException or AuthorizationRequestCompletedException or AuthorizationRequestNotFoundException)
        {
            TwoFactorChallengeCookie.Clear(context.Response);
            return Results.BadRequest(new ApiErrorResponse(ApiError.RequestExpired));
        }
    }

    private static string UserAgent(HttpContext context) => context.Request.Headers.UserAgent.ToString();

    private static string? IpAddress(HttpContext context) => context.Connection.RemoteIpAddress?.ToString();

    /// <summary>Body of <c>…/verify</c> and <c>…/recovery-code</c>; <see cref="TrustDevice"/> skips the step on this browser for a while.</summary>
    public sealed record TwoFactorCodeRequest(string? Code, bool TrustDevice)
    {
        public override string ToString() => nameof(TwoFactorCodeRequest);
    }
}
