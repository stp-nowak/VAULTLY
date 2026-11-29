using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.ReplaceRecoveryCodes;

/// <summary>
/// Gives the user new recovery codes once the session's confirmation passes with <paramref name="Code"/>; the old
/// ones stop working. Returns the new codes, shown once. Throws <see cref="TwoFactorCodeRejectedException"/> for a
/// wrong code.
/// </summary>
public sealed record ReplaceRecoveryCodesCommand(Guid UserId, Guid SessionId, AccountChangeCode Code) : ICommand<IReadOnlyList<string>>;
