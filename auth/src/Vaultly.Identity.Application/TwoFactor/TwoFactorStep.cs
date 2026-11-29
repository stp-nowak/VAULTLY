using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.TwoFactor;

/// <summary>
/// A started step of a two-factor method: its private <paramref name="State"/>, what the user is asked to do, and
/// for methods that send codes how long until another may be sent.
/// </summary>
public sealed record TwoFactorStep(ProtectedState? State, TwoFactorPrompt Prompt, TimeSpan? ResendInterval);

/// <summary>The result of checking a code; on success a provider may hand back updated credential state.</summary>
public sealed record TwoFactorCheck(bool Succeeded, ProtectedState? CredentialState)
{
    public static TwoFactorCheck Failed { get; } = new(false, null);

    public static TwoFactorCheck Passed(ProtectedState? credentialState) => new(true, credentialState);
}
