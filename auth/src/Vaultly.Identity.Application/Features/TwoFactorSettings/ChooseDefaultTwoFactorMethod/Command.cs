using Vaultly.Core.Messaging;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.ChooseDefaultTwoFactorMethod;

/// <summary>Picks the method sign-in asks for first; it must be one of the user's methods.</summary>
public sealed record ChooseDefaultTwoFactorMethodCommand(Guid UserId, TwoFactorMethod Method) : ICommand;
