namespace Vaultly.Identity.Application.Models;

/// <summary>
/// Result of a completed sign-in: redirect back to the client plus the new SSO session for the cookie, and for password
/// sign-ins the token of the device cookie that marks this browser as known.
/// </summary>
public sealed record AuthCallbackResult(string RedirectUrl, string SsoToken, DateTimeOffset SsoExpiresAt, string? DeviceToken = null);

/// <summary>
/// Tokens issued by the token endpoint (authorization_code and refresh_token grants).
/// </summary>
public sealed record TokenResult(
    string AccessToken,
    int ExpiresInSeconds,
    string RefreshToken,
    int RefreshExpiresInSeconds,
    Guid SessionId,
    AuthenticatedUserDto User);
