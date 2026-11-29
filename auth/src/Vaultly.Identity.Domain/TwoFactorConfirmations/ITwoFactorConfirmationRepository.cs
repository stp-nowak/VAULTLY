using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.TwoFactorConfirmations;

public interface ITwoFactorConfirmationRepository
{
    void Add(TwoFactorConfirmation confirmation);

    /// <summary>The newest confirmation the user started in this session, whatever its state.</summary>
    Task<TwoFactorConfirmation?> GetLatestAsync(UserId userId, SessionId sessionId, CancellationToken cancellationToken);
}
