using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;

/// <summary>The user's two-step verification as Settings shows it.</summary>
/// <param name="AvailableMethods">Every method the service offers.</param>
/// <param name="RecoveryCodesMethod">The enabled method the recovery codes back up; <c>null</c> when none gives codes.</param>
public sealed record TwoFactorStatusDto(
    IReadOnlyList<TwoFactorMethod> AvailableMethods,
    IReadOnlyList<TwoFactorMethod> EnabledMethods,
    TwoFactorMethod? DefaultMethod,
    int RecoveryCodesLeft,
    TwoFactorMethod? RecoveryCodesMethod);
