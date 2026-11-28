namespace Vaultly.Identity.Domain.PasswordResets;

public readonly record struct PasswordResetId(Guid Value)
{
    public static PasswordResetId New() => new(Guid.NewGuid());

    public static PasswordResetId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
