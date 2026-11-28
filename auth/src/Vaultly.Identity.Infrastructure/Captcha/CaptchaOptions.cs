namespace Vaultly.Identity.Infrastructure.Captcha;

/// <summary>Cloudflare Turnstile keys. Development uses Cloudflare's test keys, which always pass.</summary>
public sealed class CaptchaOptions
{
    public const string SectionName = "Captcha";

    public string SiteKey { get; set; } = string.Empty;

    /// <summary>Provide it through the environment or a secret store, never commit real values.</summary>
    public string SecretKey { get; set; } = string.Empty;

    public string VerifyEndpoint { get; set; } = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(SiteKey) && !string.IsNullOrWhiteSpace(SecretKey);
}
