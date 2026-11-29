using Vaultly.Core;

namespace Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;

/// <summary>There is no setup to finish: never started, expired, already finished or locked after wrong codes.</summary>
public sealed class TwoFactorSetupExpiredException()
    : DomainException("The two-step verification setup is no longer valid. Start again.");
