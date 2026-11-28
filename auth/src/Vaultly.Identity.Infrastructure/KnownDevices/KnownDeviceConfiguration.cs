using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Infrastructure.KnownDevices;

internal sealed class KnownDeviceConfiguration : IEntityTypeConfiguration<KnownDevice>
{
    public void Configure(EntityTypeBuilder<KnownDevice> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => KnownDeviceId.From(value));
        entity.Property(x => x.UserId)
            .HasConversion(id => id.Value, value => UserId.From(value));
        entity.Property(x => x.TokenHash)
            .HasConversion(hash => hash.Value, value => new TokenHash(value))
            .HasMaxLength(TokenHash.MaxLength)
            .IsRequired();
        entity.HasIndex(x => new { x.UserId, x.TokenHash }).IsUnique();
    }
}
