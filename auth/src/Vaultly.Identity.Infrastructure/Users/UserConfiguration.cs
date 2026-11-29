using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core.Persistence;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.Passwords;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Infrastructure.TwoFactorChallenges;
using Vaultly.Identity.PublicTypes;

namespace Vaultly.Identity.Infrastructure.Users;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    private const int RoleMaxLength = 20;

    public void Configure(EntityTypeBuilder<User> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => UserId.From(value));
        entity.Property(x => x.Email)
            .HasConversion(email => email.Value, value => new EmailAddress(value))
            .HasMaxLength(EmailAddress.MaxLength)
            .IsRequired();
        entity.Property(x => x.Name)
            .HasConversion(name => name.Value, value => new PersonName(value))
            .HasMaxLength(PersonName.MaxLength)
            .IsRequired();
        entity.Property(x => x.Role)
            .HasConversion(new WireNameConverter<UserRole>())
            .HasMaxLength(RoleMaxLength)
            .IsRequired();
        entity.Ignore(x => x.IsAdmin);
        entity.OwnsOne(x => x.Password, password =>
        {
            password.ToTable("UserPasswords");
            password.WithOwner().HasForeignKey("UserId");
            password.HasKey("UserId");
            password.Property(x => x.Hash)
                .HasConversion(hash => hash.Value, value => new PasswordHash(value))
                .HasMaxLength(PasswordHash.MaxLength)
                .IsRequired();
        });
        entity.Ignore(x => x.HasPassword);
        entity.Ignore(x => x.PasswordHash);
        entity.Property(x => x.DefaultTwoFactorMethod)
            .HasConversion(new WireNameConverter<TwoFactorMethod>())
            .HasMaxLength(TwoFactorChallengeConfiguration.MethodMaxLength);
        entity.OwnsMany(x => x.TwoFactorCredentials, credential =>
        {
            credential.ToTable("UserTwoFactorCredentials");
            credential.WithOwner().HasForeignKey("UserId");
            credential.HasKey("UserId", nameof(TwoFactorCredential.Method));
            credential.Property(x => x.Method)
                .HasConversion(new WireNameConverter<TwoFactorMethod>())
                .HasMaxLength(TwoFactorChallengeConfiguration.MethodMaxLength);
            credential.Property(x => x.State)
                .HasConversion(state => state!.Value, value => new ProtectedState(value))
                .HasMaxLength(ProtectedState.MaxLength);
        });
        entity.Navigation(x => x.TwoFactorCredentials).HasField("_twoFactorCredentials");
        entity.OwnsMany(x => x.RecoveryCodes, code =>
        {
            code.ToTable("UserRecoveryCodes");
            code.WithOwner().HasForeignKey("UserId");
            code.HasKey("UserId", nameof(RecoveryCode.Hash));
            code.Property(x => x.Hash)
                .HasConversion(hash => hash.Value, value => new TokenHash(value))
                .HasMaxLength(TokenHash.MaxLength);
            code.Ignore(x => x.IsUsed);
        });
        entity.Navigation(x => x.RecoveryCodes).HasField("_recoveryCodes");
        entity.Ignore(x => x.HasTwoFactor);
        entity.Ignore(x => x.EnabledTwoFactorMethods);
        entity.Ignore(x => x.UnusedRecoveryCodes);
        entity.HasIndex(x => x.Email).IsUnique();
        entity.HasMany(x => x.ExternalIdentities)
            .WithOne()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(x => x.ExternalIdentities).HasField("_externalIdentities");
    }
}
