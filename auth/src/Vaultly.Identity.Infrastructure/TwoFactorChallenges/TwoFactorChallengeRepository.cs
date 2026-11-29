using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.TwoFactorChallenges;

public sealed class TwoFactorChallengeRepository(IdentityDbContext dbContext) : ITwoFactorChallengeRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(TwoFactorChallenge challenge) => _dbContext.TwoFactorChallenges.Add(challenge);

    public Task<TwoFactorChallenge?> GetAsync(AuthorizationRequestId authorizationRequestId, TokenHash tokenHash, CancellationToken cancellationToken)
        => _dbContext.TwoFactorChallenges.SingleOrDefaultAsync(
            x => x.AuthorizationRequestId == authorizationRequestId && x.TokenHash == tokenHash,
            cancellationToken);
}
