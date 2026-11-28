using Vaultly.Core.Messaging;

namespace Vaultly.Identity.Application.Features.Passwords.RequestPasswordReset;

/// <summary>
/// Emails a password reset link if an account with this email exists. Completes the same way when none exists, so
/// callers cannot tell. <see cref="AuthorizationRequestId"/> is the sign-in the user started from, to return to it.
/// </summary>
public sealed record RequestPasswordResetCommand(string Email, Guid? AuthorizationRequestId) : ICommand
{
    public override string ToString() => $"{nameof(RequestPasswordResetCommand)} {{ AuthorizationRequestId = {AuthorizationRequestId} }}";
}
