using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings;

/// <summary>What the "confirm it's you" dialog shows.</summary>
/// <param name="Methods">The user's methods, to offer "use a different method".</param>
/// <param name="ResendAvailableAt">When a new code may be sent for the active method; <c>null</c> when it sends none.</param>
/// <param name="RecoveryCodes">Whether the user has unused recovery codes.</param>
public sealed record TwoFactorConfirmationDto(
    IReadOnlyList<TwoFactorMethod> Methods,
    TwoFactorMethod ActiveMethod,
    TwoFactorPrompt Prompt,
    DateTimeOffset? ResendAvailableAt,
    bool RecoveryCodes);
