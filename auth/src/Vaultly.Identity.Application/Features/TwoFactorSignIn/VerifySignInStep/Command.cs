using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.VerifySignInStep;

/// <summary>
/// Checks the code of the active two-factor step and finishes the sign-in; <paramref name="TrustDevice"/> lets this
/// browser skip the step for a while. Throws <see cref="TwoFactorCodeRejectedException"/> for a wrong code.
/// </summary>
public sealed record VerifySignInStepCommand(
    Guid AuthorizationRequestId,
    string? ChallengeToken,
    string Code,
    bool TrustDevice,
    string? DeviceToken,
    string? UserAgent,
    string? IpAddress) : ICommand<AuthCallbackResult>
{
    public override string ToString() => $"{nameof(VerifySignInStepCommand)} {{ AuthorizationRequestId = {AuthorizationRequestId} }}";
}
