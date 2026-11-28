using Vaultly.Core.Messaging;

namespace Vaultly.Identity.Application.Features.Passwords.CancelPasswordReset;

/// <summary>
/// Invalidates a password reset link its recipient did not ask for. Completes the same way for unknown, used or
/// expired links.
/// </summary>
public sealed record CancelPasswordResetCommand(string Token) : ICommand
{
    public override string ToString() => nameof(CancelPasswordResetCommand);
}
