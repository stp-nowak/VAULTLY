using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core.Persistence;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Infrastructure.TwoFactorChallenges;

namespace Vaultly.Identity.Infrastructure.TwoFactorConfirmations;

internal sealed class TwoFactorConfirmationConfiguration : IEntityTypeConfiguration<TwoFactorConfirmation>
{
    public void Configure(EntityTypeBuilder<TwoFactorConfirmation> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => TwoFactorConfirmationId.From(value));
        entity.Property(x => x.UserId)
            .HasConversion(id => id.Value, value => UserId.From(value));
        entity.Property(x => x.SessionId)
            .HasConversion(id => id.Value, value => SessionId.From(value));
        entity.Property(x => x.ActiveMethod)
            .HasConversion(new WireNameConverter<TwoFactorMethod>())
            .HasMaxLength(TwoFactorChallengeConfiguration.MethodMaxLength);
        entity.Ignore(x => x.IsLocked);
        entity.Ignore(x => x.ActiveStep);
        entity.OwnsMany(x => x.Steps, step =>
        {
            step.ToTable("TwoFactorConfirmationSteps");
            step.WithOwner().HasForeignKey("ConfirmationId");
            step.HasKey("ConfirmationId", nameof(TwoFactorChallengeStep.Method));
            step.Property(x => x.Method)
                .HasConversion(new WireNameConverter<TwoFactorMethod>())
                .HasMaxLength(TwoFactorChallengeConfiguration.MethodMaxLength);
            step.Property(x => x.State)
                .HasConversion(state => state!.Value, value => new ProtectedState(value))
                .HasMaxLength(ProtectedState.MaxLength);
        });
        entity.Navigation(x => x.Steps).HasField("_steps");
        entity.HasIndex(x => new { x.UserId, x.SessionId, x.CreatedAt });
    }
}
