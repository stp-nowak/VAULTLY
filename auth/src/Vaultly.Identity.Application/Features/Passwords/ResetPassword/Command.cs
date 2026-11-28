using Vaultly.Core.Messaging;

namespace Vaultly.Identity.Application.Features.Passwords.ResetPassword;

/// <summary>
/// Sets a new password with the token of an emailed reset link and ends every session of the account. Throws
/// <see cref="Domain.PasswordResets.PasswordResetLinkInvalidException"/> when the link is no longer valid.
/// </summary>
public sealed record ResetPasswordCommand(string Token, string Password) : ICommand
{
    public override string ToString() => nameof(ResetPasswordCommand);
}
