using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Tests;

internal sealed class InMemorySignInThrottles : ISignInThrottleRepository
{
    public List<SignInThrottle> Items { get; } = [];

    public void Add(SignInThrottle throttle) => Items.Add(throttle);

    public void Remove(SignInThrottle throttle) => Items.Remove(throttle);

    public Task<SignInThrottle?> GetAsync(UserId userId, SignInSource source, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(x => x.UserId == userId && x.Source == source));

    public Task<IReadOnlyList<SignInThrottle>> GetAllForUserAsync(UserId userId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<SignInThrottle>>(Items.Where(x => x.UserId == userId).ToList());
}

internal sealed class InMemoryKnownDevices : IKnownDeviceRepository
{
    public List<KnownDevice> Items { get; } = [];

    public void Add(KnownDevice device) => Items.Add(device);

    public Task<KnownDevice?> GetAsync(UserId userId, TokenHash tokenHash, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(x => x.UserId == userId && x.TokenHash == tokenHash));

    public Task<IReadOnlyList<KnownDevice>> GetAllForUserAsync(UserId userId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<KnownDevice>>(Items.Where(x => x.UserId == userId).ToList());
}

internal sealed class InMemoryTwoFactorChallenges : ITwoFactorChallengeRepository
{
    public List<TwoFactorChallenge> Items { get; } = [];

    public void Add(TwoFactorChallenge challenge) => Items.Add(challenge);

    public Task<TwoFactorChallenge?> GetAsync(AuthorizationRequestId authorizationRequestId, TokenHash tokenHash, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(x => x.AuthorizationRequestId == authorizationRequestId && x.TokenHash == tokenHash));
}
