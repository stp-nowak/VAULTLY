using System.Security.Cryptography;

using Vaultly.Identity.Application.Security;

namespace Vaultly.Identity.Infrastructure.Security;

public sealed class RandomOneTimeCodeGenerator : IOneTimeCodeGenerator
{
    // Base32 letters and digits without 0, 1, 8 and 9, so nothing reads like O, I or B.
    private const string RecoveryAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int RecoveryGroupLength = 5;

    public string GenerateDigits(int length) => RandomNumberGenerator.GetString("0123456789", length);

    public string GenerateRecoveryCode()
        => $"{RandomNumberGenerator.GetString(RecoveryAlphabet, RecoveryGroupLength)}-{RandomNumberGenerator.GetString(RecoveryAlphabet, RecoveryGroupLength)}";
}
