using Vaultly.Core.Messaging;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.StartSignInStep;

/// <summary>
/// Switches the two-factor page to another of the user's methods, keeping a code already sent for it, or with
/// <paramref name="Resend"/> sends a new code. Throws
/// <see cref="Domain.TwoFactorChallenges.Exceptions.TwoFactorResendTooSoonException"/> before the resend time.
/// </summary>
public sealed record StartSignInStepCommand(
    Guid AuthorizationRequestId,
    string? ChallengeToken,
    TwoFactorMethod Method,
    bool Resend) : ICommand<TwoFactorChallengeDto>
{
    public override string ToString()
        => $"{nameof(StartSignInStepCommand)} {{ AuthorizationRequestId = {AuthorizationRequestId}, Method = {Method}, Resend = {Resend} }}";
}
