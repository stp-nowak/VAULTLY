using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core.Persistence;
using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Infrastructure.SignInThrottles;

internal sealed class SignInThrottleConfiguration : IEntityTypeConfiguration<SignInThrottle>
{
    private const int SourceKindMaxLength = 20;

    public void Configure(EntityTypeBuilder<SignInThrottle> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.Ignore(x => x.Source);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => SignInThrottleId.From(value));
        entity.Property(x => x.UserId)
            .HasConversion(id => id.Value, value => UserId.From(value));
        entity.Property(x => x.SourceKind)
            .HasConversion(new WireNameConverter<SignInSourceKind>())
            .HasMaxLength(SourceKindMaxLength)
            .IsRequired();
        entity.Property(x => x.SourceKey)
            .HasMaxLength(SignInSource.MaxKeyLength)
            .IsRequired();
        entity.HasIndex(x => new { x.UserId, x.SourceKind, x.SourceKey }).IsUnique();
    }
}
