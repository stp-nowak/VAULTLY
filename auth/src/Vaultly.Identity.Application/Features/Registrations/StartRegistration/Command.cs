using Vaultly.Core.Messaging;

namespace Vaultly.Identity.Application.Features.Registrations.StartRegistration;

/// <summary>
/// Emails a link that finishes creating an account for this email, continuing a pending authorization request. When
/// the email already has an account, it emails how to sign in instead and completes the same way, so callers cannot
/// tell. Throws <see cref="Common.PasswordSignInException"/> when the CAPTCHA is not solved.
/// </summary>
public sealed record StartRegistrationCommand(
    Guid AuthorizationRequestId,
    string Email,
    string? CaptchaToken,
    string? IpAddress) : ICommand
{
    public override string ToString() => $"{nameof(StartRegistrationCommand)} {{ AuthorizationRequestId = {AuthorizationRequestId} }}";
}
