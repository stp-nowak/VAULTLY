using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.Users;

public sealed class TwoFactorStatusReadService(IdentityDbContext dbContext) : ITwoFactorStatusReadService
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public async Task<UserTwoFactorSummary?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var id = UserId.From(userId);
        var user = await _dbContext.Users
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                Methods = x.TwoFactorCredentials.Select(credential => credential.Method).ToList(),
                x.DefaultTwoFactorMethod,
                RecoveryCodesLeft = x.RecoveryCodes.Count(code => code.UsedAt == null),
            })
            .SingleOrDefaultAsync(cancellationToken);

        return user is null ? null : new UserTwoFactorSummary([.. user.Methods.Order()], user.DefaultTwoFactorMethod, user.RecoveryCodesLeft);
    }
}
