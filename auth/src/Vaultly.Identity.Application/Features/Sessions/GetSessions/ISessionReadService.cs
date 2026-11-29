namespace Vaultly.Identity.Application.Features.Sessions.GetSessions;

/// <summary>
/// Read side (CQRS) for sessions. Returns DTOs straight from storage without materialising
/// <c>Session</c> aggregates, so queries stay cheap and cannot accidentally mutate domain state.
/// </summary>
public interface ISessionReadService
{
    /// <summary>
    /// Gets the user's sessions that can still be used (not revoked; SSO period or a refresh token still valid),
    /// ordered by last use (most recent first).
    /// </summary>
    /// <param name="userId">Owner of the sessions.</param>
    /// <param name="currentSessionId">Session of the caller, flagged with <see cref="SessionDto.IsCurrent"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IReadOnlyList<SessionDto>> GetForUserAsync(Guid userId, Guid currentSessionId, CancellationToken cancellationToken);
}
