using Microsoft.EntityFrameworkCore;

using Vaultly.Identity.Application.Features.Sessions.GetSessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;

namespace Vaultly.Identity.Infrastructure.Sessions;

/// <summary>
/// EF Core implementation of the session read side. Uses <c>AsNoTracking</c> because results are
/// projected to DTOs and must never be written back through the change tracker.
/// </summary>
public sealed class SessionReadService(IdentityDbContext dbContext, TimeProvider clock) : ISessionReadService
{
    private readonly IdentityDbContext _dbContext = dbContext;
    private readonly TimeProvider _clock = clock;

    /// <summary>
    /// Gets the user's sessions that can still be used, ordered by last use, flagging the caller's current session.
    /// </summary>
    public async Task<IReadOnlyList<SessionDto>> GetForUserAsync(
        Guid userId,
        Guid currentSessionId,
        CancellationToken cancellationToken)
    {
        var ownerId = UserId.From(userId);
        var now = _clock.GetUtcNow();

        // Value objects are unwrapped in the final projection; EF evaluates it after materialising the converted columns.
        return await _dbContext.Sessions
            .AsNoTracking()
            .Where(x => x.UserId == ownerId && !x.IsRevoked)
            .Where(x => x.SsoExpiresAt > now || x.RefreshTokens.Any(token => token.RevokedAt == null && token.ExpiresAt > now))
            .OrderByDescending(x => x.LastUsedAt)
            .Select(x => new SessionDto(
                x.Id.Value,
                x.CreatedAt,
                x.LastUsedAt,
                x.UserAgent == null ? null : x.UserAgent.Value,
                x.IpAddress == null ? null : x.IpAddress.Value,
                x.Id.Value == currentSessionId))
            .ToListAsync(cancellationToken);
    }
}
