using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.Registrations;

public sealed class RegistrationRepository(IdentityDbContext dbContext) : IRegistrationRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(Registration registration) => _dbContext.Registrations.Add(registration);

    public Task<Registration?> GetByTokenHashAsync(TokenHash tokenHash, CancellationToken cancellationToken)
        => _dbContext.Registrations.SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

    public Task<Registration?> GetLatestForEmailAsync(EmailAddress email, CancellationToken cancellationToken)
        => _dbContext.Registrations
            .Where(x => x.Email == email)
            .OrderByDescending(x => x.IssuedAt)
            .FirstOrDefaultAsync(cancellationToken);
}
