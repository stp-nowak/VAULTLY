using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.ConfirmTwoFactorSetup;

/// <summary>
/// Turns the method on once the code proves its setup works. Throws <see cref="TwoFactorCodeRejectedException"/>
/// for a wrong code.
/// </summary>
public sealed record ConfirmTwoFactorSetupCommand(Guid UserId, TwoFactorMethod Method, string Code) : ICommand<ConfirmedTwoFactorSetupDto>
{
    public override string ToString() => $"{nameof(ConfirmTwoFactorSetupCommand)} {{ UserId = {UserId}, Method = {Method} }}";
}
