using Vaultly.Identity.ApiContracts;
using Vaultly.Web.Api.Features.Auth.IdentityService;
using Vaultly.Web.Api.Features.Auth.Sessions;

namespace Vaultly.Web.Api.Features.Auth;

/// <summary>
/// The user's two-step verification settings under <c>/api/auth/two-factor</c>: each route calls the Identity
/// service's <c>/account/two-factor</c> twin with the session's access token and passes its contract through, so a
/// new method needs no change here. Refusals answer 400 <c>{ "error": "…" }</c>.
/// </summary>
public static class TwoFactorSettingsEndpoints
{
    public static RouteGroupBuilder MapTwoFactorSettingsEndpoints(this RouteGroupBuilder auth)
    {
        var group = auth.MapGroup("/two-factor");

        group.MapGet("", (HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.GetTwoFactorStatusAsync(token, cancellationToken))));

        group.MapPost("/methods/{method}/setup", (string method, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.StartTwoFactorSetupAsync(token, method, restart: false, cancellationToken))));

        group.MapPost("/methods/{method}/setup/restart", (string method, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.StartTwoFactorSetupAsync(token, method, restart: true, cancellationToken))));

        group.MapPost("/methods/{method}/confirm", (string method, TwoFactorCodeRequest body, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.ConfirmTwoFactorSetupAsync(token, method, body, cancellationToken))));

        group.MapPut("/default", (DefaultTwoFactorMethodRequest body, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.ChooseDefaultTwoFactorMethodAsync(token, body, cancellationToken))));

        group.MapPost("/confirmation", (HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.StartTwoFactorConfirmationAsync(token, null, resend: false, cancellationToken))));

        group.MapPost("/confirmation/methods/{method}", (string method, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.StartTwoFactorConfirmationAsync(token, method, resend: false, cancellationToken))));

        group.MapPost("/confirmation/methods/{method}/resend", (string method, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.StartTwoFactorConfirmationAsync(token, method, resend: true, cancellationToken))));

        group.MapPost("/methods/{method}/disable", (string method, AccountChangeRequest body, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.DisableTwoFactorMethodAsync(token, method, body, cancellationToken))));

        group.MapPost("/recovery-codes", (AccountChangeRequest body, HttpContext context, IUserSessionService sessions, IIdentityServiceClient identity, CancellationToken cancellationToken)
            => WithAccessTokenAsync(context, sessions, cancellationToken, async token
                => Answer(await identity.ReplaceRecoveryCodesAsync(token, body, cancellationToken))));

        return group;
    }

    /// <summary>Runs a call with the session's access token; a session Identity no longer accepts is forgotten (401).</summary>
    internal static async Task<IResult> WithAccessTokenAsync(
        HttpContext context,
        IUserSessionService sessions,
        CancellationToken cancellationToken,
        Func<string, Task<IResult>> call)
    {
        var session = await sessions.GetActiveSessionAsync(context, cancellationToken);
        if (session is null)
        {
            return Results.Unauthorized();
        }

        try
        {
            return await call(session.AccessToken);
        }
        catch (IdentityServiceException exception) when (exception.StatusCode == StatusCodes.Status401Unauthorized)
        {
            await sessions.ForgetAsync(context, cancellationToken);
            return Results.Unauthorized();
        }
    }

    private static IResult Answer<T>(TwoFactorSettingsResult<T> result)
        where T : class
        => result.Error is { } error ? Refused(error) : Results.Ok(result.Value);

    private static IResult Answer(TwoFactorSettingsError? error)
        => error is { } refusal ? Refused(refusal) : Results.NoContent();

    private static IResult Refused(TwoFactorSettingsError error) => Results.BadRequest(new TwoFactorSettingsErrorResponse(error));
}
