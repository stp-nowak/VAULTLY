namespace Vaultly.Identity.Application.Features.TwoFactorSettings;

/// <summary>
/// The code that confirms a change of two-step verification: from the confirmation's active method, or with
/// <paramref name="IsRecoveryCode"/> one of the user's recovery codes.
/// </summary>
public sealed record AccountChangeCode(string Code, bool IsRecoveryCode)
{
    public override string ToString() => $"{nameof(AccountChangeCode)} {{ IsRecoveryCode = {IsRecoveryCode} }}";
}
