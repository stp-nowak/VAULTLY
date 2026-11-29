using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.TwoFactor;

/// <summary>
/// Everything specific to one <see cref="TwoFactorMethod"/>. The sign-in and settings flows never know which method
/// they run: they ask its provider to start a step, describe it and check a code. Register one per method with
/// <see cref="TwoFactorServiceCollectionExtensions.AddTwoFactorMethod{TProvider}"/>.
/// </summary>
public interface ITwoFactorMethodProvider
{
    TwoFactorMethod Method { get; }

    /// <summary>Whether turning this method on gives the user recovery codes (it can be lost, like a phone).</summary>
    bool IssuesRecoveryCodes { get; }

    /// <summary>Starts a sign-in step, e.g. emails a new code; the returned state goes into the challenge.</summary>
    Task<TwoFactorStep> StartChallengeAsync(User user, TwoFactorCredential credential, CancellationToken cancellationToken);

    /// <summary>What the user is asked to do in a step this provider started.</summary>
    TwoFactorPrompt Describe(User user);

    /// <summary>
    /// Checks a code against the credential's and the step's state. Never throws for a wrong or malformed code.
    /// </summary>
    TwoFactorCheck Check(ProtectedState? credentialState, ProtectedState? stepState, string code, DateTimeOffset now);
}
