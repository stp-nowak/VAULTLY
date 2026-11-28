namespace Vaultly.Identity.Infrastructure.Email;

/// <summary>The mail server the Identity service sends its emails through. An empty <see cref="Host"/> sends nothing.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;

    /// <summary>Upgrades the connection with STARTTLS; switch off only for a local mail catcher.</summary>
    public bool UseStartTls { get; set; } = true;

    public string Username { get; set; } = string.Empty;

    /// <summary>Provide it through the environment or a secret store, never commit real values.</summary>
    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "Vaultly";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}
