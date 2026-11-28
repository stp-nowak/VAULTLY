namespace Vaultly.Identity.Domain.KnownDevices;

public readonly record struct KnownDeviceId(Guid Value)
{
    public static KnownDeviceId New() => new(Guid.NewGuid());

    public static KnownDeviceId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
