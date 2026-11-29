using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

public sealed class TwoFactorMethodAlreadyEnabledException(TwoFactorMethod method)
    : DomainException($"Two-factor method {method} is already turned on.");
