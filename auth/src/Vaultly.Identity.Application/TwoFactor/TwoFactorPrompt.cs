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
}

/// <summary>What the user is asked to do in a two-factor step.</summary>
/// <param name="Destination">Where a code went, partly hidden (e.g. <c>a***@example.com</c>); only for <see cref="TwoFactorPromptKind.CodeSent"/>.</param>
public sealed record TwoFactorPrompt(TwoFactorPromptKind Kind, string? Destination = null)
{
    public static TwoFactorPrompt EnterGeneratedCode { get; } = new(TwoFactorPromptKind.EnterGeneratedCode);

    public static TwoFactorPrompt CodeSentTo(string destination) => new(TwoFactorPromptKind.CodeSent, destination);
}
