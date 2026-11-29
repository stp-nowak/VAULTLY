using Vaultly.Identity.Application.Models;

namespace Vaultly.Identity.Application.SignIn;

/// <summary>Where a sign-in stands after its first step (password or provider).</summary>
public abstract record SignInResult;

/// <summary>Signed in: the browser goes on to the client with a new SSO session.</summary>
public sealed record SignInCompleted(AuthCallbackResult Result) : SignInResult;

/// <summary>
/// The user has two-factor sign-in on: the browser gets <paramref name="ChallengeToken"/> in a cookie and the login UI
/// asks for a code before any session exists.
/// </summary>
public sealed record TwoFactorRequired(Guid AuthorizationRequestId, string ChallengeToken, DateTimeOffset ExpiresAt) : SignInResult;

/// <summary>The browser a sign-in comes from.</summary>
public sealed record SignInContext(string? UserAgent, string? IpAddress, string? DeviceToken);

/// <summary>What a completed sign-in does with the browser's known-device record.</summary>
public enum DeviceHandling
{
    /// <summary>Leave it alone (provider sign-ins without a two-factor step).</summary>
    Ignore,

    /// <summary>Register or refresh the browser as a known device.</summary>
    Remember,

    /// <summary>Also let it skip the two-factor step for a while.</summary>
    RememberAndTrust,
}
