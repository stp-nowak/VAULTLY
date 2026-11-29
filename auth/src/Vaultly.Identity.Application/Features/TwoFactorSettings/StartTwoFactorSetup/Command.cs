using Vaultly.Core.Messaging;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorSetup;

/// <summary>
/// Starts turning a method on, or shows the setup already started; with <paramref name="Restart"/> starts over
/// (e.g. sends a new code). Throws <see cref="Domain.TwoFactorChallenges.Exceptions.TwoFactorResendTooSoonException"/>
/// before a new code may be sent.
/// </summary>
public sealed record StartTwoFactorSetupCommand(Guid UserId, TwoFactorMethod Method, bool Restart) : ICommand<TwoFactorSetupDto>;
