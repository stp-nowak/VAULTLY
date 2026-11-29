using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

/// <summary>Recovery codes exist only while the user has at least one two-factor method.</summary>
public sealed class TwoFactorNotEnabledException()
    : DomainException("Two-factor sign-in is not turned on.");
