namespace Vaultly.Identity.Domain.Users.TwoFactor;

/// <summary>
/// A second step a user can turn on for signing in. Each value has exactly one method provider in the application
/// layer; adding a method means adding a value and its provider, nothing else.
/// </summary>
public enum TwoFactorMethod
{
    Authenticator,
    Email,
}
