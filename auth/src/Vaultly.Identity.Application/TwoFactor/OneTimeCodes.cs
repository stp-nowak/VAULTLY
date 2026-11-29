using System.Security.Cryptography;
using System.Text;

namespace Vaultly.Identity.Application.TwoFactor;

/// <summary>How typed codes are compared: spaces and dashes are ignored, letters are case-insensitive.</summary>
public static class OneTimeCodes
{
    public const int MaxLength = 64;

    public static string Normalize(string? code)
        => code is null || code.Length > MaxLength
            ? string.Empty
            : string.Concat(code.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    /// <summary>Compares in constant time, so the time taken tells nothing about how much of a code was right.</summary>
    public static bool Matches(string expected, string? typed)
    {
        var normalized = Normalize(typed);
        return normalized.Length > 0
               && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Normalize(expected)), Encoding.UTF8.GetBytes(normalized));
    }
}
