using Vaultly.Core;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.Users.Events;
using Vaultly.Identity.Domain.Users.ExternalIdentities;
using Vaultly.Identity.Domain.Users.Passwords;
using Vaultly.Identity.Domain.Users.Passwords.Events;
using Vaultly.Identity.Domain.Users.Roles;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Events;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;
using Vaultly.Identity.PublicTypes;

namespace Vaultly.Identity.Domain.Users;

public sealed class User : AggregateRoot
{
    private readonly List<ExternalIdentity> _externalIdentities = new();
    private readonly List<TwoFactorCredential> _twoFactorCredentials = new();
    private readonly List<RecoveryCode> _recoveryCodes = new();

    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private User()
    {
    }

    public UserId Id { get; private set; }
    public EmailAddress Email { get; private set; } = null!;
    public PersonName Name { get; private set; } = null!;
    public bool EmailVerified { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public UserRole Role { get; private set; }
    public PasswordCredential? Password { get; private set; }

    /// <summary>The method a two-factor sign-in starts with; set exactly while a method is turned on.</summary>
    public TwoFactorMethod? DefaultTwoFactorMethod { get; private set; }

    public bool IsAdmin => Role == UserRole.Admin;
    public bool HasPassword => Password is not null;
    public PasswordHash? PasswordHash => Password?.Hash;

    public IReadOnlyCollection<ExternalIdentity> ExternalIdentities => _externalIdentities.AsReadOnly();
    public IReadOnlyCollection<TwoFactorCredential> TwoFactorCredentials => _twoFactorCredentials.AsReadOnly();
    public IReadOnlyCollection<RecoveryCode> RecoveryCodes => _recoveryCodes.AsReadOnly();

    public bool HasTwoFactor => _twoFactorCredentials.Count > 0;
    public IReadOnlyList<TwoFactorMethod> EnabledTwoFactorMethods => _twoFactorCredentials.Select(x => x.Method).Order().ToList();
    public int UnusedRecoveryCodes => _recoveryCodes.Count(x => !x.IsUsed);

    /// <summary>
    /// Creates a new user aggregate with the required invariants enforced.
    /// </summary>
    public static User Create(EmailAddress email, PersonName name, bool emailVerified, DateTimeOffset now)
    {
        var user = new User
        {
            Id = UserId.New(),
            Email = email,
            Name = name,
            EmailVerified = emailVerified,
            CreatedAt = now,
            Role = UserRole.User
        };

        user.RaiseDomainEvent(new UserRegistered(user.Id, user.Email, user.Name, user.EmailVerified));
        return user;
    }

    /// <summary>
    /// Registers a user who signs in with email and password from an emailed registration link, which proved they own
    /// the email, so it is verified.
    /// </summary>
    public static User RegisterWithPassword(EmailAddress email, PersonName name, PasswordHash passwordHash, DateTimeOffset now)
    {
        var user = Create(email, name, emailVerified: true, now);
        user.Password = PasswordCredential.Create(passwordHash, now);
        return user;
    }

    public void SetPassword(PasswordHash passwordHash, DateTimeOffset now)
    {
        AssignPassword(passwordHash, now);
        RaiseDomainEvent(new UserPasswordSet(Id));
    }

    /// <summary>
    /// Sets a new password from a redeemed reset link (also the first password of an account without one). Following
    /// the emailed link proves the user owns the email, so it becomes verified.
    /// </summary>
    public void ResetPassword(PasswordHash passwordHash, DateTimeOffset now)
    {
        AssignPassword(passwordHash, now);
        RaiseDomainEvent(new UserPasswordSet(Id));

        if (!EmailVerified)
        {
            EmailVerified = true;
            RaiseDomainEvent(new UserProfileUpdated(Id, Name, EmailVerified));
        }
    }

    /// <summary>Stores the same password hashed with newer parameters (no change for the user).</summary>
    public void UpgradePasswordHash(PasswordHash passwordHash)
    {
        Password?.Rehash(passwordHash);
    }

    public void ClearPassword()
    {
        if (!HasPassword)
        {
            return;
        }

        Password = null;
        RaiseDomainEvent(new UserPasswordRemoved(Id));
    }

    private void AssignPassword(PasswordHash passwordHash, DateTimeOffset now)
    {
        if (Password is null)
        {
            Password = PasswordCredential.Create(passwordHash, now);
            return;
        }

        Password.Replace(passwordHash, now);
    }

    /// <summary>
    /// A provider that verified the email signs in to this account. If the email was not verified yet (the account was
    /// registered with a password nobody confirmed), the password is removed, because whoever set it may not own the
    /// email. Returns whether that happened, so the caller can also end the account's sessions.
    /// </summary>
    public bool SecureWithVerifiedEmail()
    {
        if (EmailVerified)
        {
            return false;
        }

        ClearPassword();
        EmailVerified = true;
        RaiseDomainEvent(new UserProfileUpdated(Id, Name, EmailVerified));
        return true;
    }

    /// <summary>
    /// Updates the user profile details.
    /// </summary>
    public void UpdateProfile(PersonName name, bool emailVerified)
    {
        var changed = Name != name || EmailVerified != emailVerified;
        Name = name;
        EmailVerified = emailVerified;

        if (changed)
        {
            RaiseDomainEvent(new UserProfileUpdated(Id, Name, EmailVerified));
        }
    }

    /// <summary>
    /// Gives the user another role. Only <see cref="Services.RoleAssignment"/> calls it, because whether an admin
    /// may lose the role depends on the other users.
    /// </summary>
    internal void ChangeRole(UserRole role)
    {
        if (Role == role)
        {
            return;
        }

        var previousRole = Role;
        Role = role;
        RaiseDomainEvent(new UserRoleChanged(Id, previousRole, role));
    }

    /// <summary>
    /// Links a new external identity to the user.
    /// </summary>
    public ExternalIdentity LinkExternalIdentity(
        ProviderId providerId,
        ProviderUserId providerUserId,
        EmailAddress email,
        PersonName name,
        DateTimeOffset now)
    {
        if (_externalIdentities.Any(x => x.ProviderId == providerId && x.ProviderUserId == providerUserId))
        {
            throw new DuplicateExternalIdentityException(providerId.Value, providerUserId.Value);
        }

        var identity = ExternalIdentity.Create(Id, providerId, providerUserId, email, name, now);
        _externalIdentities.Add(identity);
        RaiseDomainEvent(new ExternalIdentityLinked(Id, identity.Id, providerId, providerUserId));
        return identity;
    }

    /// <summary>Turns a two-factor method on; the first one becomes the default.</summary>
    public void EnableTwoFactor(TwoFactorMethod method, ProtectedState? state, DateTimeOffset now)
    {
        if (FindTwoFactorCredential(method) is not null)
        {
            throw new TwoFactorMethodAlreadyEnabledException(method);
        }

        _twoFactorCredentials.Add(TwoFactorCredential.Create(method, state, now));
        DefaultTwoFactorMethod ??= method;
        RaiseDomainEvent(new TwoFactorEnabled(Id, method));
    }

    /// <summary>
    /// Turns a two-factor method off. The default moves to another enabled method; without any left, two-factor
    /// sign-in is off and the recovery codes are gone.
    /// </summary>
    public void DisableTwoFactor(TwoFactorMethod method)
    {
        _twoFactorCredentials.Remove(GetTwoFactorCredential(method));
        if (!HasTwoFactor)
        {
            DefaultTwoFactorMethod = null;
            _recoveryCodes.Clear();
        }
        else if (DefaultTwoFactorMethod == method)
        {
            DefaultTwoFactorMethod = EnabledTwoFactorMethods[0];
        }

        RaiseDomainEvent(new TwoFactorDisabled(Id, method));
    }

    public void ChooseDefaultTwoFactorMethod(TwoFactorMethod method)
    {
        GetTwoFactorCredential(method);
        DefaultTwoFactorMethod = method;
    }

    public TwoFactorCredential GetTwoFactorCredential(TwoFactorMethod method)
        => FindTwoFactorCredential(method) ?? throw new TwoFactorMethodNotEnabledException(method);

    /// <summary>Keeps what a method's provider updated after a code was accepted (e.g. the last time step used).</summary>
    public void UpdateTwoFactorState(TwoFactorMethod method, ProtectedState? state)
        => GetTwoFactorCredential(method).Update(state);

    /// <summary>Replaces every recovery code, used or not, with new ones (only their hashes).</summary>
    public void ReplaceRecoveryCodes(IReadOnlyCollection<TokenHash> hashes)
    {
        if (!HasTwoFactor)
        {
            throw new TwoFactorNotEnabledException();
        }

        _recoveryCodes.Clear();
        _recoveryCodes.AddRange(hashes.Distinct().Select(RecoveryCode.Create));
        RaiseDomainEvent(new RecoveryCodesReplaced(Id, _recoveryCodes.Count));
    }

    /// <summary>Removes every recovery code, e.g. when the last method that gave them is turned off.</summary>
    public void DiscardRecoveryCodes() => _recoveryCodes.Clear();

    /// <summary>Uses an unused recovery code with this hash; <c>false</c> when there is none.</summary>
    public bool RedeemRecoveryCode(TokenHash hash, DateTimeOffset now)
    {
        var code = _recoveryCodes.FirstOrDefault(x => !x.IsUsed && x.Hash == hash);
        if (code is null)
        {
            return false;
        }

        code.MarkUsed(now);
        RaiseDomainEvent(new RecoveryCodeRedeemed(Id, UnusedRecoveryCodes));
        return true;
    }

    /// <summary>The user proved they read mail sent to <see cref="Email"/>, e.g. by entering an emailed code.</summary>
    public void ConfirmEmailVerified()
    {
        if (EmailVerified)
        {
            return;
        }

        EmailVerified = true;
        RaiseDomainEvent(new UserProfileUpdated(Id, Name, EmailVerified));
    }

    private TwoFactorCredential? FindTwoFactorCredential(TwoFactorMethod method)
        => _twoFactorCredentials.SingleOrDefault(x => x.Method == method);
}
