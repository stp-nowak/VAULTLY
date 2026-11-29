using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn;

/// <summary>A pending challenge with the sign-in and the user it belongs to.</summary>
internal sealed record PendingChallenge(TwoFactorChallenge Challenge, AuthorizationRequest Request, User User);

internal static class SignInChallenges
{
    /// <summary>
    /// Loads the challenge the browser's cookie belongs to; throws <see cref="TwoFactorChallengeExpiredException"/>
    /// unless it and its sign-in are still pending.
    /// </summary>
    public static async Task<PendingChallenge> LoadAsync(
        ITwoFactorChallengeRepository challenges,
        IAuthorizationRequestRepository requests,
        IUserRepository users,
        ITokenHasher tokenHasher,
        Guid authorizationRequestId,
        string? challengeToken,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var requestId = AuthorizationRequestId.From(authorizationRequestId);
        var tokenHash = SubmittedTokens.HashOrNull(challengeToken, tokenHasher) ?? throw new TwoFactorChallengeExpiredException();
        var challenge = await challenges.GetAsync(requestId, tokenHash, cancellationToken) ?? throw new TwoFactorChallengeExpiredException();
        challenge.EnsurePending(now);

        var request = await requests.GetByIdAsync(requestId, cancellationToken) ?? throw new AuthorizationRequestNotFoundException();
        request.EnsurePending(now);

        var user = await users.GetByIdAsync(challenge.UserId, cancellationToken) ?? throw new TwoFactorChallengeExpiredException();
        return new PendingChallenge(challenge, request, user);
    }

    public static async Task StartStepAsync(
        PendingChallenge pending,
        TwoFactorMethods methods,
        TwoFactorMethod method,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        pending.Challenge.EnsureCanStartStep(method, now);
        var credential = pending.User.GetTwoFactorCredential(method);
        var step = await methods.For(method).StartChallengeAsync(pending.User, credential, cancellationToken);
        pending.Challenge.StartStep(method, step.State, step.ResendInterval, now);
    }

    public static TwoFactorChallengeDto Describe(PendingChallenge pending, TwoFactorMethods methods)
    {
        var (challenge, _, user) = pending;
        var step = challenge.ActiveStep ?? throw new InvalidOperationException("The challenge has no active step.");
        return new TwoFactorChallengeDto(
            user.EnabledTwoFactorMethods,
            user.DefaultTwoFactorMethod ?? step.Method,
            step.Method,
            methods.For(step.Method).Describe(user),
            step.ResendAvailableAt,
            user.UnusedRecoveryCodes > 0);
    }

    /// <summary>Passes the challenge and finishes the sign-in it interrupted.</summary>
    public static AuthCallbackResult Pass(
        PendingChallenge pending,
        SignInGate gate,
        SignInContext context,
        KnownDevice? knownDevice,
        DeviceHandling device,
        bool secondFactorVerified,
        DateTimeOffset now)
    {
        pending.Challenge.Pass(now);
        return gate.Complete(
            pending.User.Id, pending.Request, pending.Challenge.AuthMethod, context, knownDevice, device, secondFactorVerified, now);
    }
}
