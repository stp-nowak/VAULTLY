using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.PasswordResets;

public interface IPasswordResetRepository
{
    void Add(PasswordReset reset);

    Task<PasswordReset?> GetByTokenHashAsync(TokenHash tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// The user's most recently issued link, whatever its state: the only one that can still be pending.
    /// </summary>
    Task<PasswordReset?> GetLatestForUserAsync(UserId userId, CancellationToken cancellationToken);
}
