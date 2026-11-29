using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

public sealed class TwoFactorMethodNotEnabledException(TwoFactorMethod method)
    : DomainException($"Two-factor method {method} is not turned on.");
