namespace Vaultly.Identity.Domain.SignInThrottles;

public readonly record struct SignInThrottleId(Guid Value)
{
    public static SignInThrottleId New() => new(Guid.NewGuid());

    public static SignInThrottleId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
