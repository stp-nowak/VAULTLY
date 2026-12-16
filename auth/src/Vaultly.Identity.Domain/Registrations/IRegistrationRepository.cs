using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.Registrations;

public interface IRegistrationRepository
{
    void Add(Registration registration);

    Task<Registration?> GetByTokenHashAsync(TokenHash tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// The most recently issued link for this email, whatever its state: the only one that can still be pending.
    /// </summary>
    Task<Registration?> GetLatestForEmailAsync(EmailAddress email, CancellationToken cancellationToken);
}
