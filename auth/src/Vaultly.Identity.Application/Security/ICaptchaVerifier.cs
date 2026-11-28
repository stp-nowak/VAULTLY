namespace Vaultly.Identity.Application.Security;

/// <summary>Tells people from bots on public forms (registration) by the token of a CAPTCHA widget.</summary>
public interface ICaptchaVerifier
{
    /// <summary>Public key the login UI renders the widget with.</summary>
    string SiteKey { get; }

    /// <summary>
    /// Whether the token proves a solved challenge. A token works once; any failure, including an unreachable
    /// verification service, answers <c>false</c>.
    /// </summary>
    Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken);
}
