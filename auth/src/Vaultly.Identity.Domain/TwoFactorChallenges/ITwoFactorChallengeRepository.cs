using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Sessions;

namespace Vaultly.Identity.Domain.TwoFactorChallenges;

public interface ITwoFactorChallengeRepository
{
    void Add(TwoFactorChallenge challenge);

    /// <summary>The challenge of this sign-in whose browser cookie has this hash.</summary>
    Task<TwoFactorChallenge?> GetAsync(AuthorizationRequestId authorizationRequestId, TokenHash tokenHash, CancellationToken cancellationToken);
}
