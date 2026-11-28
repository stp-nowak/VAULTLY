using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.SignInThrottles;

public interface ISignInThrottleRepository
{
    void Add(SignInThrottle throttle);

    void Remove(SignInThrottle throttle);

    Task<SignInThrottle?> GetAsync(UserId userId, SignInSource source, CancellationToken cancellationToken);

    Task<IReadOnlyList<SignInThrottle>> GetAllForUserAsync(UserId userId, CancellationToken cancellationToken);
}
