using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Models;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.OpenSignInChallenge;

/// <summary>
/// Opens the two-factor page of a sign-in. A browser the user trusts finishes the sign-in right away; otherwise the
/// default method's step starts (e.g. a code is emailed) unless a step is already running. Throws
/// <see cref="Domain.TwoFactorChallenges.Exceptions.TwoFactorChallengeExpiredException"/> without a pending challenge.
/// </summary>
public sealed record OpenSignInChallengeCommand(
    Guid AuthorizationRequestId,
    string? ChallengeToken,
    string? DeviceToken,
    string? UserAgent,
    string? IpAddress) : ICommand<OpenSignInChallengeResult>
{
    public override string ToString() => $"{nameof(OpenSignInChallengeCommand)} {{ AuthorizationRequestId = {AuthorizationRequestId} }}";
}

/// <summary>Exactly one is set: the finished sign-in, or the challenge to show.</summary>
public sealed record OpenSignInChallengeResult(AuthCallbackResult? Completed, TwoFactorChallengeDto? Challenge);
