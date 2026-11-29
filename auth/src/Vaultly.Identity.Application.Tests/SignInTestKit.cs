using Microsoft.Extensions.Options;

using Moq;

using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;

namespace Vaultly.Identity.Application.Tests;

internal static class SignInTestKit
{
    public static SignInGate Gate(
        ISessionRepository sessions,
        ITokenGenerator tokenGenerator,
        ITokenHasher tokenHasher,
        IOptions<IdentityOptions> options,
        IKnownDeviceRepository? devices = null,
        ITwoFactorChallengeRepository? challenges = null)
        => new(
            challenges ?? new InMemoryTwoFactorChallenges(),
            sessions,
            devices ?? new Mock<IKnownDeviceRepository>().Object,
            tokenGenerator,
            tokenHasher,
            options);

    /// <summary>The finished sign-in; fails the test when a two-factor step was required instead.</summary>
    public static AuthCallbackResult Completed(this SignInResult result)
        => result is SignInCompleted { Result: var completed }
            ? completed
            : throw new InvalidOperationException($"Expected a completed sign-in, got {result}.");
}
