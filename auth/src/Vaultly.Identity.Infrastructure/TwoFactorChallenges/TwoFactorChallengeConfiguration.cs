using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core.Persistence;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Infrastructure.TwoFactorChallenges;

internal sealed class TwoFactorChallengeConfiguration : IEntityTypeConfiguration<TwoFactorChallenge>
{
    internal const int MethodMaxLength = 30;

    public void Configure(EntityTypeBuilder<TwoFactorChallenge> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => TwoFactorChallengeId.From(value));
        entity.Property(x => x.UserId)
            .HasConversion(id => id.Value, value => UserId.From(value));
        entity.Property(x => x.AuthorizationRequestId)
            .HasConversion(id => id.Value, value => AuthorizationRequestId.From(value));
        entity.Property(x => x.AuthMethod)
            .HasConversion(method => method.Value, value => new AuthMethod(value))
            .HasMaxLength(AuthMethod.MaxLength)
            .IsRequired();
        entity.Property(x => x.TokenHash)
            .HasConversion(hash => hash.Value, value => new TokenHash(value))
            .HasMaxLength(TokenHash.MaxLength)
            .IsRequired();
        entity.Property(x => x.ActiveMethod)
            .HasConversion(new WireNameConverter<TwoFactorMethod>())
            .HasMaxLength(MethodMaxLength);
        entity.Ignore(x => x.IsLocked);
        entity.Ignore(x => x.ActiveStep);
        entity.OwnsMany(x => x.Steps, step =>
        {
            step.ToTable("TwoFactorChallengeSteps");
            step.WithOwner().HasForeignKey("ChallengeId");
            step.HasKey("ChallengeId", nameof(TwoFactorChallengeStep.Method));
            step.Property(x => x.Method)
                .HasConversion(new WireNameConverter<TwoFactorMethod>())
                .HasMaxLength(MethodMaxLength);
            step.Property(x => x.State)
                .HasConversion(state => state!.Value, value => new ProtectedState(value))
                .HasMaxLength(ProtectedState.MaxLength);
        });
        entity.Navigation(x => x.Steps).HasField("_steps");
        entity.HasIndex(x => x.TokenHash).IsUnique();
        entity.HasIndex(x => x.ExpiresAt);
    }
}
