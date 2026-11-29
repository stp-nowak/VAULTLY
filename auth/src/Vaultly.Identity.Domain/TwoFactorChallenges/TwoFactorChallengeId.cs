namespace Vaultly.Identity.Domain.TwoFactorChallenges;

public readonly record struct TwoFactorChallengeId(Guid Value)
{
    public static TwoFactorChallengeId New() => new(Guid.NewGuid());

    public static TwoFactorChallengeId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
