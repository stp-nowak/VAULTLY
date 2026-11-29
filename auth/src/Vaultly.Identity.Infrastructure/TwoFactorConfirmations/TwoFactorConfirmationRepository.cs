using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.TwoFactorConfirmations;

public sealed class TwoFactorConfirmationRepository(IdentityDbContext dbContext) : ITwoFactorConfirmationRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(TwoFactorConfirmation confirmation) => _dbContext.TwoFactorConfirmations.Add(confirmation);

    public Task<TwoFactorConfirmation?> GetLatestAsync(UserId userId, SessionId sessionId, CancellationToken cancellationToken)
        => _dbContext.TwoFactorConfirmations
            .Where(x => x.UserId == userId && x.SessionId == sessionId)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
}
