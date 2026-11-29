using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.TwoFactorSetups;

public interface ITwoFactorSetupRepository
{
    void Add(TwoFactorSetup setup);

    /// <summary>The user's setup of this method, whatever its state; a user has at most one per method.</summary>
    Task<TwoFactorSetup?> GetAsync(UserId userId, TwoFactorMethod method, CancellationToken cancellationToken);
}
