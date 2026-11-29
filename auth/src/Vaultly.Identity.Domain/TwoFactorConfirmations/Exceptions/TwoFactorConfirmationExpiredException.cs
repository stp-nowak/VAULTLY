using Vaultly.Core;

namespace Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;

/// <summary>There is no confirmation to use: never started, expired, already used or locked after wrong codes.</summary>
public sealed class TwoFactorConfirmationExpiredException()
    : DomainException("The confirmation is no longer valid. Start again.");
