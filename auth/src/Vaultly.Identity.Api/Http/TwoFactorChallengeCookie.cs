namespace Vaultly.Identity.Api.Http;

/// <summary>
/// Ties a browser to the two-factor step of its sign-in: only the browser that passed the first step can enter the
/// code. Sent only to the login UI API.
/// </summary>
public static class TwoFactorChallengeCookie
{
    public const string Name = "vaultly_2fa";

    private const string Path = "/api/authorization-requests";

    /// <summary>
    /// Writes the cookie. SameSite=Lax, not Strict: after a provider sign-in it is set on the redirect back from the
    /// provider's site, which Strict would treat as cross-site for the following requests of that navigation.
    /// </summary>
    public static void Set(HttpResponse response, string challengeToken, DateTimeOffset expiresAt)
        => response.Cookies.Append(Name, challengeToken, BuildOptions(expiresAt));

    public static string? Read(HttpRequest request)
        => request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    public static void Clear(HttpResponse response) => response.Cookies.Delete(Name, BuildOptions(expiresAt: null));

    private static CookieOptions BuildOptions(DateTimeOffset? expiresAt)
        => new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = Path,
            IsEssential = true,
            Expires = expiresAt,
        };
}
