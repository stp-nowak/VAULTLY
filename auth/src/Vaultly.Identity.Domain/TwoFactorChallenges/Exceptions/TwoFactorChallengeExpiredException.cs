using Vaultly.Core;

namespace Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;

/// <summary>The challenge is unknown, expired, already passed or locked after too many wrong codes.</summary>
public sealed class TwoFactorChallengeExpiredException()
    : DomainException("The two-factor sign-in is no longer valid. Sign in again.");
