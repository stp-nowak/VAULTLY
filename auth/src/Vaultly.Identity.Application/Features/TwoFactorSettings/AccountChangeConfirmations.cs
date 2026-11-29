using Serilog;

using Vaultly.Core;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings;

internal static class AccountChangeConfirmations
{
    public static async Task<User> LoadUserAsync(IUserRepository users, Guid userId, CancellationToken cancellationToken)
        => await users.GetByIdAsync(UserId.From(userId), cancellationToken) ?? throw new SignedInUserNotFoundException();

    public static async Task StartStepAsync(
        TwoFactorConfirmation confirmation,
        User user,
        TwoFactorMethods methods,
        TwoFactorMethod method,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        confirmation.EnsureCanStartStep(method, now);
        var step = await methods.For(method).StartChallengeAsync(user, user.GetTwoFactorCredential(method), cancellationToken);
        confirmation.StartStep(method, step.State, step.ResendInterval, now);
    }

    public static TwoFactorConfirmationDto Describe(TwoFactorConfirmation confirmation, User user, TwoFactorMethods methods)
    {
        var step = confirmation.ActiveStep ?? throw new InvalidOperationException("The confirmation has no active step.");
        return new TwoFactorConfirmationDto(
            user.EnabledTwoFactorMethods,
            step.Method,
            methods.For(step.Method).Describe(user),
            step.ResendAvailableAt,
            user.UnusedRecoveryCodes > 0);
    }

    /// <summary>
    /// Uses the session's pending confirmation with the code. A wrong code is counted and saved before
    /// <see cref="TwoFactorCodeRejectedException"/> is thrown; the caller saves the rest after its change.
    /// </summary>
    public static async Task ConfirmAsync(
        ITwoFactorConfirmationRepository confirmations,
        IUnitOfWork unitOfWork,
        TwoFactorMethods methods,
        ITokenHasher tokenHasher,
        ILogger logger,
        User user,
        Guid sessionId,
        AccountChangeCode code,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var confirmation = await confirmations.GetLatestAsync(user.Id, SessionId.From(sessionId), cancellationToken)
                           ?? throw new TwoFactorConfirmationExpiredException();
        confirmation.EnsurePending(now);

        if (!Passes(confirmation, user, methods, tokenHasher, code, now))
        {
            confirmation.RecordFailedAttempt(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            logger.Warning(
                "Wrong code confirming a two-step verification change for user {UserId}, attempt {Attempt} of {MaxAttempts}",
                user.Id.Value, confirmation.FailedAttempts, TwoFactorConfirmation.MaxFailedAttempts);
            throw new TwoFactorCodeRejectedException();
        }

        confirmation.Confirm(now);
    }

    private static bool Passes(
        TwoFactorConfirmation confirmation,
        User user,
        TwoFactorMethods methods,
        ITokenHasher tokenHasher,
        AccountChangeCode code,
        DateTimeOffset now)
    {
        if (code.IsRecoveryCode)
        {
            var normalized = OneTimeCodes.Normalize(code.Code);
            return normalized.Length > 0 && user.RedeemRecoveryCode(new TokenHash(tokenHasher.HashToken(normalized)), now);
        }

        if (confirmation.ActiveStep is not { } step)
        {
            return false;
        }

        var check = methods.For(step.Method).Check(user.GetTwoFactorCredential(step.Method).State, step.State, code.Code, now);
        if (check.Succeeded)
        {
            user.UpdateTwoFactorState(step.Method, check.CredentialState);
        }

        return check.Succeeded;
    }
}
