namespace Vaultly.Identity.Domain.TwoFactorConfirmations;

public readonly record struct TwoFactorConfirmationId(Guid Value)
{
    public static TwoFactorConfirmationId New() => new(Guid.NewGuid());

    public static TwoFactorConfirmationId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
