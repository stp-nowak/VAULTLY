namespace Vaultly.Identity.Application.Features.TwoFactorSettings.ConfirmTwoFactorSetup;

/// <param name="RecoveryCodes">
/// New recovery codes, when the method gives them and the user had none left; shown once, never stored unhashed.
/// </param>
public sealed record ConfirmedTwoFactorSetupDto(IReadOnlyList<string>? RecoveryCodes)
{
    public override string ToString() => $"{nameof(ConfirmedTwoFactorSetupDto)} {{ RecoveryCodes = {RecoveryCodes?.Count ?? 0} }}";
}
