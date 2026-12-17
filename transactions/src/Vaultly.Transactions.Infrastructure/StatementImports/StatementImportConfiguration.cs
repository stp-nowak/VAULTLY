using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core.Amounts;
using Vaultly.Core.Persistence;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Infrastructure.StatementImports;

internal sealed class StatementImportConfiguration : IEntityTypeConfiguration<StatementImport>
{
    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<StatementImport> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => new StatementImportId(value))
            .ValueGeneratedNever();
        entity.Property(x => x.OwnerId)
            .HasConversion(id => id.Value, value => new OwnerId(value));
        entity.Property(x => x.AccountId)
            .HasConversion(id => id.Value, value => new AccountId(value));
        entity.Property(x => x.Currency)
            .HasConversion(currency => currency.Code, value => new Currency(value))
            .HasMaxLength(Currency.Length)
            .IsFixedLength()
            .IsRequired();
        entity.Property(x => x.Format)
            .HasConversion(new WireNameConverter<StatementFormat>())
            .HasMaxLength(EnumMaxLength)
            .IsRequired();
        entity.Property(x => x.Status)
            .HasConversion(new WireNameConverter<StatementImportStatus>())
            .HasMaxLength(EnumMaxLength)
            .IsRequired();
        entity.Property(x => x.DeclineReason)
            .HasConversion(new WireNameConverter<DeclineReason>())
            .HasMaxLength(EnumMaxLength);
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.HasIndex(x => new { x.OwnerId, x.ImportedAt });
    }
}
