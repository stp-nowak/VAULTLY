using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Security;

/// <summary>Encrypts secrets that must be read back later, such as authenticator keys, for storage.</summary>
public interface ISecretProtector
{
    ProtectedState Protect(string secret);

    /// <summary>The secret, or <c>null</c> when the state cannot be decrypted (e.g. the key is gone).</summary>
    string? Unprotect(ProtectedState state);
}
