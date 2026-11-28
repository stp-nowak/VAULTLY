using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.SignInThrottles;

/// <summary>
/// Repository for sign-in throttle aggregates backed by the identity DbContext.
/// </summary>
public sealed class SignInThrottleRepository(IdentityDbContext dbContext) : ISignInThrottleRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(SignInThrottle throttle) => _dbContext.SignInThrottles.Add(throttle);

    public void Remove(SignInThrottle throttle) => _dbContext.SignInThrottles.Remove(throttle);

    public Task<SignInThrottle?> GetAsync(UserId userId, SignInSource source, CancellationToken cancellationToken)
        => _dbContext.SignInThrottles.SingleOrDefaultAsync(
            x => x.UserId == userId && x.SourceKind == source.Kind && x.SourceKey == source.Key,
            cancellationToken);

    public async Task<IReadOnlyList<SignInThrottle>> GetAllForUserAsync(UserId userId, CancellationToken cancellationToken)
        => await _dbContext.SignInThrottles.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
}
