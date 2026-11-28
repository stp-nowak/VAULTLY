using Vaultly.Core;
using Vaultly.Identity.Domain.KnownDevices;

namespace Vaultly.Identity.Domain.SignInThrottles;

/// <summary>Where password attempts for an account come from: a known device, or else a client address.</summary>
public sealed record SignInSource
{
    public const int MaxKeyLength = 64;

    private const string UnknownAddress = "unknown";

    public SignInSource(SignInSourceKind kind, string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength)
        {
            throw new InvalidValueException($"Sign-in source key must be 1 to {MaxKeyLength} characters.");
        }

        Kind = kind;
        Key = key;
    }

    public SignInSourceKind Kind { get; }
    public string Key { get; }

    public static SignInSource ForDevice(KnownDeviceId deviceId) => new(SignInSourceKind.KnownDevice, deviceId.ToString());

    public static SignInSource ForAddress(string? ipAddress)
        => new(SignInSourceKind.Address, string.IsNullOrWhiteSpace(ipAddress) ? UnknownAddress : ipAddress.Trim());
}
