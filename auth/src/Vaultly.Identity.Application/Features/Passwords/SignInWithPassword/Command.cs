using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.SignIn;

namespace Vaultly.Identity.Application.Features.Passwords.SignInWithPassword;

/// <summary>
/// Signs a user in with email and password for a pending authorization request. Throws
/// <see cref="Common.PasswordSignInException"/> for wrong credentials (also for an unknown email, or while wrong passwords have paused this device or address).
/// A user with two-factor sign-in on gets a challenge instead of a session, unless this browser is trusted.
/// </summary>
public sealed record SignInWithPasswordCommand(
    Guid AuthorizationRequestId,
    string Email,
    string Password,
    string? UserAgent,
    string? IpAddress,
    string? DeviceToken = null) : ICommand<SignInResult>
{
    public override string ToString() => $"{nameof(SignInWithPasswordCommand)} {{ AuthorizationRequestId = {AuthorizationRequestId} }}";
}
