using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.KnownDevices;

/// <summary>
/// Repository for known device aggregates backed by the identity DbContext.
/// </summary>
public sealed class KnownDeviceRepository(IdentityDbContext dbContext) : IKnownDeviceRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(KnownDevice device) => _dbContext.KnownDevices.Add(device);

    public async Task<IReadOnlyList<KnownDevice>> GetAllForUserAsync(UserId userId, CancellationToken cancellationToken)
        => await _dbContext.KnownDevices.Where(x => x.UserId == userId).ToListAsync(cancellationToken);

    public Task<KnownDevice?> GetAsync(UserId userId, TokenHash tokenHash, CancellationToken cancellationToken)
        => _dbContext.KnownDevices.SingleOrDefaultAsync(x => x.UserId == userId && x.TokenHash == tokenHash, cancellationToken);
}
