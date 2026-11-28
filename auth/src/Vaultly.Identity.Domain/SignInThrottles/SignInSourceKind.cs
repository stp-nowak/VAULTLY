namespace Vaultly.Identity.Domain.SignInThrottles;

public enum SignInSourceKind
{
    /// <summary>A browser the user signed in from before (<see cref="KnownDevices.KnownDevice"/>).</summary>
    KnownDevice,

    /// <summary>Any other browser, told apart by its client address.</summary>
    Address,
}
