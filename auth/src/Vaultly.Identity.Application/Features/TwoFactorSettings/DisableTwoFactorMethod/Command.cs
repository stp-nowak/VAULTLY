using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.DisableTwoFactorMethod;

/// <summary>
/// Turns a method off once the session's confirmation passes with <paramref name="Code"/>; every browser trusted to
/// skip the step must pass it again. Throws <see cref="TwoFactorCodeRejectedException"/> for a wrong code.
/// </summary>
public sealed record DisableTwoFactorMethodCommand(Guid UserId, Guid SessionId, TwoFactorMethod Method, AccountChangeCode Code) : ICommand;
