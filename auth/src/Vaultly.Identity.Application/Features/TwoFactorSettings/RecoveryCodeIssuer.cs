using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings;

internal static class RecoveryCodeIssuer
{
    public const int Count = 10;

    /// <summary>Gives the user a new set of recovery codes; returns them, the only time they exist unhashed.</summary>
    public static IReadOnlyList<string> Replace(User user, IOneTimeCodeGenerator generator, ITokenHasher hasher)
    {
        var codes = new HashSet<string>();
        while (codes.Count < Count)
        {
            codes.Add(generator.GenerateRecoveryCode());
        }

        user.ReplaceRecoveryCodes([.. codes.Select(code => new TokenHash(hasher.HashToken(OneTimeCodes.Normalize(code))))]);
        return [.. codes];
    }
}
