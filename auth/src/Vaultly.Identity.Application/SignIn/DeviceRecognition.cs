using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.SignIn;

/// <summary>A known device and the token for its cookie.</summary>
internal sealed record RememberedDevice(KnownDevice Device, string Token);

internal static class DeviceRecognition
{
    private const int TokenBytes = 32;

    public static async Task<KnownDevice?> FindAsync(
        IKnownDeviceRepository devices,
        ITokenHasher tokenHasher,
        UserId userId,
        string? deviceToken,
        CancellationToken cancellationToken)
        => SubmittedTokens.HashOrNull(deviceToken, tokenHasher) is { } tokenHash
            ? await devices.GetAsync(userId, tokenHash, cancellationToken)
            : null;

    /// <summary>
    /// Keeps a known device's cookie, or registers the browser for the user under a new token, which the caller puts
    /// in the device cookie. A token the browser sent is never adopted: a planted one would let someone else's wrong
    /// passwords count against this device.
    /// </summary>
    public static RememberedDevice Remember(
        IKnownDeviceRepository devices,
        ITokenGenerator tokenGenerator,
        ITokenHasher tokenHasher,
        UserId userId,
        KnownDevice? knownDevice,
        string? deviceToken,
        DateTimeOffset now)
    {
        if (knownDevice is not null && deviceToken is not null)
        {
            knownDevice.MarkUsed(now);
            return new RememberedDevice(knownDevice, deviceToken);
        }

        var token = tokenGenerator.GenerateToken(TokenBytes);
        var device = KnownDevice.Register(userId, new TokenHash(tokenHasher.HashToken(token)), now);
        devices.Add(device);
        return new RememberedDevice(device, token);
    }
}
