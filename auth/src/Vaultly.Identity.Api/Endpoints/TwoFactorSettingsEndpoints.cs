using MediatR;

using Vaultly.Core;
using Vaultly.Identity.Api.Http;
using Vaultly.Identity.ApiContracts;
using Vaultly.Identity.Application.Features.TwoFactorSettings;
using Vaultly.Identity.Application.Features.TwoFactorSettings.ChooseDefaultTwoFactorMethod;
using Vaultly.Identity.Application.Features.TwoFactorSettings.ConfirmTwoFactorSetup;
using Vaultly.Identity.Application.Features.TwoFactorSettings.DisableTwoFactorMethod;
using Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;
using Vaultly.Identity.Application.Features.TwoFactorSettings.ReplaceRecoveryCodes;
using Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorConfirmation;
using Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorSetup;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;
using Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

using ContractPromptKind = Vaultly.Identity.ApiContracts.TwoFactorPromptKind;
using PromptKind = Vaultly.Identity.Application.TwoFactor.TwoFactorPromptKind;

namespace Vaultly.Identity.Api.Endpoints;

/// <summary>
/// The signed-in user's two-step verification settings, authenticated with a bearer access token. Payloads are the
/// <c>Vaultly.Identity.ApiContracts</c> types; refusals are <see cref="TwoFactorSettingsErrorResponse"/> (400).
/// </summary>
public static class TwoFactorSettingsEndpoints
{
    public const string RoutePrefix = "/account/two-factor";

    /// <summary>
    /// Maps <c>GET /account/two-factor</c>, setup (<c>methods/{method}/setup</c>, <c>…/setup/restart</c>,
    /// <c>…/confirm</c>), <c>PUT default</c>, the confirmation step (<c>confirmation</c>,
    /// <c>confirmation/methods/{method}</c>, <c>…/resend</c>) and the changes it guards
    /// (<c>methods/{method}/disable</c>, <c>recovery-codes</c>).
    /// </summary>
    public static IEndpointRouteBuilder MapTwoFactorSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup(RoutePrefix).RequireAuthorization();

        api.MapGet("", GetStatusAsync);
        api.MapPost("/methods/{method}/setup", (string method, HttpContext context, ISender sender)
            => StartSetupAsync(method, restart: false, context, sender));
        api.MapPost("/methods/{method}/setup/restart", (string method, HttpContext context, ISender sender)
            => StartSetupAsync(method, restart: true, context, sender));
        api.MapPost("/methods/{method}/confirm", ConfirmSetupAsync);
        api.MapPut("/default", ChooseDefaultAsync);
        api.MapPost("/confirmation", (HttpContext context, ISender sender)
            => StartConfirmationAsync(null, resend: false, context, sender));
        api.MapPost("/confirmation/methods/{method}", (string method, HttpContext context, ISender sender)
            => StartConfirmationAsync(method, resend: false, context, sender));
        api.MapPost("/confirmation/methods/{method}/resend", (string method, HttpContext context, ISender sender)
            => StartConfirmationAsync(method, resend: true, context, sender));
        api.MapPost("/methods/{method}/disable", DisableAsync);
        api.MapPost("/recovery-codes", ReplaceRecoveryCodesAsync);
        return app;
    }

    internal static Task<IResult> GetStatusAsync(HttpContext context, ISender sender)
        => RunAsync(context, null, async (user, _) =>
        {
            var status = await sender.Send(new GetTwoFactorStatusQuery(user), context.RequestAborted);
            return Results.Ok(new TwoFactorStatusResponse(
                [.. status.AvailableMethods.Select(WireNames.Of)],
                [.. status.EnabledMethods.Select(WireNames.Of)],
                status.DefaultMethod is { } method ? WireNames.Of(method) : null,
                status.RecoveryCodesLeft,
                status.RecoveryCodesMethod is { } codesMethod ? WireNames.Of(codesMethod) : null));
        });

    internal static Task<IResult> StartSetupAsync(string method, bool restart, HttpContext context, ISender sender)
        => RunAsync(context, method, async (user, twoFactorMethod) =>
        {
            var setup = await sender.Send(new StartTwoFactorSetupCommand(user, twoFactorMethod!.Value, restart), context.RequestAborted);
            return Results.Ok(new TwoFactorSetupResponse(ToResponse(setup.Prompt), setup.ResendAvailableAt));
        });

    internal static Task<IResult> ConfirmSetupAsync(string method, TwoFactorCodeRequest body, HttpContext context, ISender sender)
        => RunAsync(context, method, async (user, twoFactorMethod) =>
        {
            var confirmed = await sender.Send(
                new ConfirmTwoFactorSetupCommand(user, twoFactorMethod!.Value, body.Code ?? string.Empty), context.RequestAborted);
            return Results.Ok(new TwoFactorSetupConfirmedResponse(confirmed.RecoveryCodes));
        });

    internal static Task<IResult> ChooseDefaultAsync(DefaultTwoFactorMethodRequest body, HttpContext context, ISender sender)
        => RunAsync(context, body.Method ?? string.Empty, async (user, twoFactorMethod) =>
        {
            await sender.Send(new ChooseDefaultTwoFactorMethodCommand(user, twoFactorMethod!.Value), context.RequestAborted);
            return Results.NoContent();
        });

    internal static Task<IResult> StartConfirmationAsync(string? method, bool resend, HttpContext context, ISender sender)
        => RunAsync(context, method, async (user, twoFactorMethod) =>
        {
            var confirmation = await sender.Send(
                new StartTwoFactorConfirmationCommand(user, SessionId(context), twoFactorMethod, resend), context.RequestAborted);
            return Results.Ok(new TwoFactorConfirmationResponse(
                [.. confirmation.Methods.Select(WireNames.Of)],
                WireNames.Of(confirmation.ActiveMethod),
                ToResponse(confirmation.Prompt),
                confirmation.ResendAvailableAt,
                confirmation.RecoveryCodes));
        });

    internal static Task<IResult> DisableAsync(string method, AccountChangeRequest body, HttpContext context, ISender sender)
        => RunAsync(context, method, async (user, twoFactorMethod) =>
        {
            await sender.Send(
                new DisableTwoFactorMethodCommand(user, SessionId(context), twoFactorMethod!.Value, ToCode(body)), context.RequestAborted);
            return Results.NoContent();
        });

    internal static Task<IResult> ReplaceRecoveryCodesAsync(AccountChangeRequest body, HttpContext context, ISender sender)
        => RunAsync(context, null, async (user, _) =>
        {
            var codes = await sender.Send(new ReplaceRecoveryCodesCommand(user, SessionId(context), ToCode(body)), context.RequestAborted);
            return Results.Ok(new RecoveryCodesResponse(codes));
        });

    internal static TwoFactorPromptResponse ToResponse(TwoFactorPrompt prompt)
        => new(
            prompt.Kind switch
            {
                PromptKind.EnterGeneratedCode => ContractPromptKind.EnterGeneratedCode,
                PromptKind.CodeSent => ContractPromptKind.CodeSent,
                PromptKind.ScanQrCode => ContractPromptKind.ScanQrCode,
                _ => throw new InvalidOperationException($"Prompt kind {prompt.Kind} has no contract."),
            },
            prompt.Destination,
            prompt.KeyUri,
            prompt.Key);

    private static AccountChangeCode ToCode(AccountChangeRequest body) => new(body.Code ?? string.Empty, body.IsRecoveryCode);

    // Both claims are checked in RunAsync before any handler runs.
    private static Guid SessionId(HttpContext context) => context.User.GetSessionId()!.Value;

    /// <summary>
    /// Runs a call for the signed-in user with the route's method parsed (<c>null</c> when the route has none) and
    /// turns the refusals of two-step verification into <see cref="TwoFactorSettingsErrorResponse"/>.
    /// </summary>
    private static async Task<IResult> RunAsync(HttpContext context, string? method, Func<Guid, TwoFactorMethod?, Task<IResult>> call)
    {
        var userId = context.User.GetUserId();
        if (userId is null || context.User.GetSessionId() is null)
        {
            return Results.Unauthorized();
        }

        TwoFactorMethod? twoFactorMethod = null;
        if (method is not null)
        {
            if (!WireNames.TryParse<TwoFactorMethod>(method, out var parsed))
            {
                return Refused(TwoFactorSettingsError.InvalidInput);
            }

            twoFactorMethod = parsed;
        }

        try
        {
            return await call(userId.Value, twoFactorMethod);
        }
        catch (SignedInUserNotFoundException)
        {
            return Results.Unauthorized();
        }
        catch (TwoFactorCodeRejectedException)
        {
            return Refused(TwoFactorSettingsError.InvalidCode);
        }
        catch (Exception ex) when (ex is TwoFactorSetupExpiredException or TwoFactorConfirmationExpiredException)
        {
            return Refused(TwoFactorSettingsError.Expired);
        }
        catch (TwoFactorConfirmationLockedException)
        {
            return Refused(TwoFactorSettingsError.TooManyAttempts);
        }
        catch (TwoFactorResendTooSoonException)
        {
            return Refused(TwoFactorSettingsError.ResendTooSoon);
        }
        catch (Exception ex) when (ex is TwoFactorMethodNotEnabledException or TwoFactorNotEnabledException)
        {
            return Refused(TwoFactorSettingsError.MethodNotEnabled);
        }
        catch (TwoFactorMethodAlreadyEnabledException)
        {
            return Refused(TwoFactorSettingsError.MethodAlreadyEnabled);
        }
    }

    private static IResult Refused(TwoFactorSettingsError error) => Results.BadRequest(new TwoFactorSettingsErrorResponse(error));
}
