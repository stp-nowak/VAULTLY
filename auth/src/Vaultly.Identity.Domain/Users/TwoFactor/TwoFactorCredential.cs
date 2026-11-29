namespace Vaultly.Identity.Domain.Users.TwoFactor;

/// <summary>
/// A two-factor method the user turned on. Part of the <see cref="User"/> aggregate; what the method needs to check
/// codes (e.g. an authenticator secret) is its provider's <see cref="State"/>.
/// </summary>
public sealed class TwoFactorCredential
{
    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private TwoFactorCredential()
    {
    }

    public TwoFactorMethod Method { get; private set; }
    public DateTimeOffset EnabledAt { get; private set; }
    public ProtectedState? State { get; private set; }

    internal static TwoFactorCredential Create(TwoFactorMethod method, ProtectedState? state, DateTimeOffset now)
        => new() { Method = method, State = state, EnabledAt = now };

    internal void Update(ProtectedState? state) => State = state;
}
