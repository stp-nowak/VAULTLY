using Vaultly.Identity.Domain.Sessions;

namespace Vaultly.Identity.Application.Features.Registrations.GetRegistration;

public interface IRegistrationReadService
{
    /// <summary>The registration with this token hash while it is pending at <paramref name="now"/>.</summary>
    Task<RegistrationDto?> FindPendingAsync(TokenHash tokenHash, DateTimeOffset now, CancellationToken cancellationToken);
}
