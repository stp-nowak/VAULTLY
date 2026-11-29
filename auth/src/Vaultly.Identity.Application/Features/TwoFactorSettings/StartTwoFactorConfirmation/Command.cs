using Vaultly.Core.Messaging;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorConfirmation;

/// <summary>
/// Opens "confirm it's you" in a session: without <paramref name="Method"/> the session's pending confirmation, or a
/// new one on the default method; with it switches to that method, keeping a code already sent, or with
/// <paramref name="Resend"/> sends a new code. Throws
/// <see cref="Domain.TwoFactorConfirmations.Exceptions.TwoFactorConfirmationLockedException"/> after too many wrong codes.
/// </summary>
public sealed record StartTwoFactorConfirmationCommand(Guid UserId, Guid SessionId, TwoFactorMethod? Method, bool Resend)
    : ICommand<TwoFactorConfirmationDto>;
