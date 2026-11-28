using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Domain.PasswordResets;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.PasswordResets;

/// <summary>
/// Repository for password reset aggregates backed by the identity DbContext.
/// </summary>
public sealed class PasswordResetRepository(IdentityDbContext dbContext) : IPasswordResetRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(PasswordReset reset) => _dbContext.PasswordResets.Add(reset);

    public Task<PasswordReset?> GetByTokenHashAsync(TokenHash tokenHash, CancellationToken cancellationToken)
        => _dbContext.PasswordResets.SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

    public Task<PasswordReset?> GetLatestForUserAsync(UserId userId, CancellationToken cancellationToken)
        => _dbContext.PasswordResets
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.IssuedAt)
            .FirstOrDefaultAsync(cancellationToken);
}
