using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.SignIn;

namespace Vaultly.Identity.Application.Features.ExternalLogin.HandleOAuthCallback;

/// <summary>
/// Finishes a provider sign-in; a user with two-factor sign-in on gets a challenge instead of a session.
/// </summary>
public sealed record HandleOAuthCallbackCommand(
    string ProviderId,
    string Code,
    string State,
    string? UserAgent,
    string? IpAddress) : ICommand<SignInResult>;
