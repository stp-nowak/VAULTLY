namespace Vaultly.Identity.Domain.Registrations;

public readonly record struct RegistrationId(Guid Value)
{
    public static RegistrationId New() => new(Guid.NewGuid());

    public static RegistrationId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
