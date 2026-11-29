using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Domain.TwoFactorSetups;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.TwoFactorSetups;

public sealed class TwoFactorSetupRepository(IdentityDbContext dbContext) : ITwoFactorSetupRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(TwoFactorSetup setup) => _dbContext.TwoFactorSetups.Add(setup);

    public Task<TwoFactorSetup?> GetAsync(UserId userId, TwoFactorMethod method, CancellationToken cancellationToken)
        => _dbContext.TwoFactorSetups.SingleOrDefaultAsync(x => x.UserId == userId && x.Method == method, cancellationToken);
}
