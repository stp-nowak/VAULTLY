namespace Vaultly.Identity.Domain.Users.Passwords;

/// <summary>
/// A user's password: only its hash and when it was last set. Part of the <see cref="User"/> aggregate, stored in its
/// own table so the user record holds no password data.
/// </summary>
public sealed class PasswordCredential
{
    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private PasswordCredential()
    {
    }

    public PasswordHash Hash { get; private set; } = null!;
    public DateTimeOffset SetAt { get; private set; }

    internal static PasswordCredential Create(PasswordHash hash, DateTimeOffset now) => new() { Hash = hash, SetAt = now };

    internal void Replace(PasswordHash hash, DateTimeOffset now)
    {
        Hash = hash;
        SetAt = now;
    }

    internal void Rehash(PasswordHash hash) => Hash = hash;
}
