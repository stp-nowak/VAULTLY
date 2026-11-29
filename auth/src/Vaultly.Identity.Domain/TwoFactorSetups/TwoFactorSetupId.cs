namespace Vaultly.Identity.Domain.TwoFactorSetups;

public readonly record struct TwoFactorSetupId(Guid Value)
{
    public static TwoFactorSetupId New() => new(Guid.NewGuid());

    public static TwoFactorSetupId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
