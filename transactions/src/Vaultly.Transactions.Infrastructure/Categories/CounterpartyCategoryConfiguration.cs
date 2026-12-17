using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core.Persistence;
using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Infrastructure.Categories;

internal sealed class CounterpartyCategoryConfiguration : IEntityTypeConfiguration<CounterpartyCategory>
{
    public const int CategoryMaxLength = 30;

    public void Configure(EntityTypeBuilder<CounterpartyCategory> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => new { x.OwnerId, x.Counterparty });
        entity.Property(x => x.OwnerId)
            .HasConversion(id => id.Value, value => new OwnerId(value));
        entity.Property(x => x.Counterparty)
            .HasConversion(counterparty => counterparty.Value, value => Counterparty.FromKey(value))
            .HasMaxLength(Counterparty.MaxLength);
        entity.Property(x => x.Category)
            .HasConversion(new WireNameConverter<TransactionCategory>())
            .HasMaxLength(CategoryMaxLength)
            .IsRequired();
    }
}
