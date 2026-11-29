using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn;

/// <summary>What the login UI shows on the two-factor page.</summary>
/// <param name="Methods">The user's methods, to offer "use a different method".</param>
/// <param name="ResendAvailableAt">When a new code may be sent for the active method; <c>null</c> when it sends none.</param>
/// <param name="RecoveryCodes">Whether the user has unused recovery codes.</param>
public sealed record TwoFactorChallengeDto(
    IReadOnlyList<TwoFactorMethod> Methods,
    TwoFactorMethod DefaultMethod,
    TwoFactorMethod ActiveMethod,
    TwoFactorPrompt Prompt,
    DateTimeOffset? ResendAvailableAt,
    bool RecoveryCodes);
