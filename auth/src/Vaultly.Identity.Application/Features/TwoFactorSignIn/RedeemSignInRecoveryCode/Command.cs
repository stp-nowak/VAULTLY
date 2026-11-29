using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.RedeemSignInRecoveryCode;

/// <summary>
/// Uses one of the user's recovery codes instead of a two-factor method and finishes the sign-in. Throws
/// <see cref="TwoFactorCodeRejectedException"/> for an unknown or used code.
/// </summary>
public sealed record RedeemSignInRecoveryCodeCommand(
    Guid AuthorizationRequestId,
    string? ChallengeToken,
    string Code,
    bool TrustDevice,
    string? DeviceToken,
    string? UserAgent,
    string? IpAddress) : ICommand<AuthCallbackResult>
{
    public override string ToString() => $"{nameof(RedeemSignInRecoveryCodeCommand)} {{ AuthorizationRequestId = {AuthorizationRequestId} }}";
}
