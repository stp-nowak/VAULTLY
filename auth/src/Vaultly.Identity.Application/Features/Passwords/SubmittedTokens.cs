using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.Sessions;

namespace Vaultly.Identity.Application.Features.Passwords;

internal static class SubmittedTokens
{
    // Tokens we issue (reset links, device cookies) are 43 characters; anything far longer is not ours and not worth hashing.
    private const int MaxLength = 256;

    public static TokenHash? HashOrNull(string? token, ITokenHasher tokenHasher)
        => string.IsNullOrWhiteSpace(token) || token.Length > MaxLength ? null : new TokenHash(tokenHasher.HashToken(token));
}
