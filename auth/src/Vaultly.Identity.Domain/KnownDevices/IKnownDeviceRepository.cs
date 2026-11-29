using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.KnownDevices;

public interface IKnownDeviceRepository
{
    void Add(KnownDevice device);

    /// <summary>The user's known device with this device cookie, if the browser was registered for that user.</summary>
    Task<KnownDevice?> GetAsync(UserId userId, TokenHash tokenHash, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnownDevice>> GetAllForUserAsync(UserId userId, CancellationToken cancellationToken);
}
