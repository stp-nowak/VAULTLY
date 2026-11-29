using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;

/// <summary>The user's two-step verification as Settings shows it.</summary>
/// <param name="AvailableMethods">Every method the service offers.</param>
/// <param name="CanReplaceRecoveryCodes">Whether one of the user's methods gives recovery codes, so they can get new ones.</param>
public sealed record TwoFactorStatusDto(
    IReadOnlyList<TwoFactorMethod> AvailableMethods,
    IReadOnlyList<TwoFactorMethod> EnabledMethods,
    TwoFactorMethod? DefaultMethod,
    int RecoveryCodesLeft,
    bool CanReplaceRecoveryCodes);
