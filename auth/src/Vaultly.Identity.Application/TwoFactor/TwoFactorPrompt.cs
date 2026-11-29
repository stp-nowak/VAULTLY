namespace Vaultly.Identity.Application.TwoFactor;

/// <summary>
/// The kinds of things a two-factor step asks of the user. The UIs render by kind, never by method, so a new method
/// needs UI work only when it needs a new kind.
/// </summary>
public enum TwoFactorPromptKind
{
    /// <summary>Enter the code an app generates.</summary>
    EnterGeneratedCode,

    /// <summary>Enter the code sent to <see cref="TwoFactorPrompt.Destination"/>.</summary>
    CodeSent,

    /// <summary>
    /// Setup only: add <see cref="TwoFactorPrompt.Key"/> to an app (as a QR code of <see cref="TwoFactorPrompt.KeyUri"/>
    /// or typed in), then enter the code it generates.
    /// </summary>
    ScanQrCode,
}

/// <summary>What the user is asked to do in a two-factor step.</summary>
/// <param name="Destination">Where a code went, partly hidden (e.g. <c>a***@example.com</c>); only for <see cref="TwoFactorPromptKind.CodeSent"/>.</param>
/// <param name="KeyUri">The <c>otpauth://</c> URI apps read from a QR code; only for <see cref="TwoFactorPromptKind.ScanQrCode"/>.</param>
/// <param name="Key">The same key for typing in; only for <see cref="TwoFactorPromptKind.ScanQrCode"/>.</param>
public sealed record TwoFactorPrompt(TwoFactorPromptKind Kind, string? Destination = null, string? KeyUri = null, string? Key = null)
{
    public static TwoFactorPrompt EnterGeneratedCode { get; } = new(TwoFactorPromptKind.EnterGeneratedCode);

    public static TwoFactorPrompt CodeSentTo(string destination) => new(TwoFactorPromptKind.CodeSent, destination);

    public static TwoFactorPrompt ScanQrCode(string keyUri, string key) => new(TwoFactorPromptKind.ScanQrCode, KeyUri: keyUri, Key: key);

    // A setup key is a secret: never in logs.
    public override string ToString() => $"{nameof(TwoFactorPrompt)} {{ Kind = {Kind} }}";
}
