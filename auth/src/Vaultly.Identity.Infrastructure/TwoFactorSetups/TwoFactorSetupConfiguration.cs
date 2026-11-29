using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core.Persistence;
using Vaultly.Identity.Domain.TwoFactorSetups;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Infrastructure.TwoFactorChallenges;

namespace Vaultly.Identity.Infrastructure.TwoFactorSetups;

internal sealed class TwoFactorSetupConfiguration : IEntityTypeConfiguration<TwoFactorSetup>
{
    public void Configure(EntityTypeBuilder<TwoFactorSetup> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => TwoFactorSetupId.From(value));
        entity.Property(x => x.UserId)
            .HasConversion(id => id.Value, value => UserId.From(value));
        entity.Property(x => x.Method)
            .HasConversion(new WireNameConverter<TwoFactorMethod>())
            .HasMaxLength(TwoFactorChallengeConfiguration.MethodMaxLength);
        entity.Property(x => x.State)
            .HasConversion(state => state!.Value, value => new ProtectedState(value))
            .HasMaxLength(ProtectedState.MaxLength);
        entity.Ignore(x => x.IsLocked);
        entity.HasIndex(x => new { x.UserId, x.Method }).IsUnique();
    }
}
