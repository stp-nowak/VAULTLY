using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Application.Features.Registrations.GetRegistration;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.Registrations;

public sealed class RegistrationReadService(IdentityDbContext dbContext) : IRegistrationReadService
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public async Task<RegistrationDto?> FindPendingAsync(TokenHash tokenHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var registration = await _dbContext.Registrations
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
        if (registration is null || !registration.IsPending(now))
        {
            return null;
        }

        return await _dbContext.Users.AnyAsync(x => x.Email == registration.Email, cancellationToken)
            ? null
            : new RegistrationDto(registration.Email.Value);
    }
}
