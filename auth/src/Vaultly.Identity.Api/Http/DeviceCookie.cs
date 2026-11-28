namespace Vaultly.Identity.Api.Http;

/// <summary>
/// Marks a browser that has signed in with a password as a known device of that user, so wrong passwords from other
/// browsers can never pause it. Sent only to the password sign-in and registration endpoints.
/// </summary>
public static class DeviceCookie
{
    public const string Name = "vaultly_device";

    private const string Path = "/api/authorization-requests";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);

    /// <summary>
    /// Writes the cookie. SameSite=Strict is enough: the login UI calls these endpoints from its own origin.
    /// </summary>
    public static void Set(HttpResponse response, string deviceToken)
        => response.Cookies.Append(Name, deviceToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow + Lifetime,
        });

    public static string? Read(HttpRequest request)
        => request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
}
