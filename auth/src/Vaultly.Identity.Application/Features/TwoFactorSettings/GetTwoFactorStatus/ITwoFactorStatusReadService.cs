using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;

/// <summary>Read side of a user's two-step verification.</summary>
public interface ITwoFactorStatusReadService
{
    /// <summary>The user's methods, default and unused recovery codes; <c>null</c> for an unknown user.</summary>
    Task<UserTwoFactorSummary?> GetAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed record UserTwoFactorSummary(IReadOnlyList<TwoFactorMethod> EnabledMethods, TwoFactorMethod? DefaultMethod, int RecoveryCodesLeft);
