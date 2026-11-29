using System.Security.Cryptography;

using Microsoft.AspNetCore.DataProtection;

using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Infrastructure.Security;

/// <summary>ASP.NET Core Data Protection with the key ring in the Identity database.</summary>
public sealed class DataProtectionSecretProtector(IDataProtectionProvider dataProtectionProvider) : ISecretProtector
{
    private const string Purpose = "Vaultly.Identity.TwoFactor";

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(Purpose);

    public ProtectedState Protect(string secret) => new(_protector.Protect(secret));

    public string? Unprotect(ProtectedState state)
    {
        try
        {
            return _protector.Unprotect(state.Value);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
