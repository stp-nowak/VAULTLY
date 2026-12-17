using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Vaultly.Core;
using Vaultly.Core.Amounts;
using Vaultly.Core.Persistence;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Infrastructure.Categories;

namespace Vaultly.Transactions.Infrastructure.Transactions;

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    /// <summary>
    /// Database-generated, ever-growing number of each transaction: the order transactions were recorded in, unique, so
    /// pages of the list (cursor = day + sequence) never skip or repeat transactions of the same day.
    /// </summary>
    public const string Sequence = nameof(Sequence);

    private const int EnumMaxLength = 20;

    public void Configure(EntityTypeBuilder<Transaction> entity)
    {
        entity.Ignore(x => x.DomainEvents);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id)
            .HasConversion(id => id.Value, value => new TransactionId(value))
            .ValueGeneratedNever();
        entity.Property(x => x.OwnerId)
            .HasConversion(id => id.Value, value => new OwnerId(value));
        entity.Property(x => x.AccountId)
            .HasConversion(id => id.Value, value => new AccountId(value));
        entity.Property(x => x.Amount).HasPrecision(Money.Precision, Money.Scale);
        entity.Property(x => x.PostedAmount).HasPrecision(Money.Precision, Money.Scale);
        entity.Property(x => x.Currency)
            .HasConversion(currency => currency.Code, value => new Currency(value))
            .HasMaxLength(Currency.Length)
            .IsFixedLength()
            .IsRequired();
        entity.Property(x => x.Description)
            .HasConversion(description => description.Value, value => new TransactionDescription(value))
            .HasMaxLength(TransactionDescription.MaxLength)
            .IsRequired();
        entity.Property(x => x.Source)
            .HasConversion(new WireNameConverter<TransactionSource>())
            .HasMaxLength(EnumMaxLength)
            .IsRequired();
        entity.Property(x => x.ImportId)
            .HasConversion(id => id!.Value.Value, value => new StatementImportId(value));
        entity.Property(x => x.BankReference)
            .HasConversion(reference => reference!.Value, value => new BankReference(value))
            .HasMaxLength(BankReference.MaxLength);
        entity.Property(x => x.Title)
            .HasConversion(title => title!.Value, value => TransactionTitle.From(value))
            .HasMaxLength(TransactionTitle.MaxLength);
        entity.Property(x => x.CounterpartyAccount)
            .HasConversion(account => account!.Value, value => CounterpartyAccount.From(value))
            .HasMaxLength(CounterpartyAccount.Length);
        entity.Property(x => x.Note)
            .HasConversion(note => note!.Value, value => TransactionNote.From(value))
            .HasMaxLength(TransactionNote.MaxLength);
        entity.Property(x => x.Counterparty)
            .HasConversion(counterparty => counterparty!.Value, value => Counterparty.FromKey(value))
            .HasMaxLength(Counterparty.MaxLength);
        entity.Property(x => x.Category)
            .HasConversion(new WireNameConverter<TransactionCategory>())
            .HasMaxLength(CounterpartyCategoryConfiguration.CategoryMaxLength)
            .IsRequired();
        entity.Property(x => x.CategorySource)
            .HasConversion(new WireNameConverter<CategorySource>())
            .HasMaxLength(EnumMaxLength)
            .IsRequired();
        entity.Property(x => x.Status)
            .HasConversion(new WireNameConverter<TransactionStatus>())
            .HasMaxLength(EnumMaxLength)
            .IsRequired();
        entity.Property(x => x.PendingStep)
            .HasConversion(new WireNameConverter<PostingStep>())
            .HasMaxLength(EnumMaxLength);
        entity.Property(x => x.DeclineReason)
            .HasConversion(new WireNameConverter<DeclineReason>())
            .HasMaxLength(EnumMaxLength);
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.Property<long>(Sequence).UseIdentityAlwaysColumn();
        entity.HasIndex(nameof(Transaction.OwnerId), nameof(Transaction.BookedOn), Sequence);
        entity.HasIndex(x => x.AccountId);
        entity.HasIndex(x => x.ImportId);
        entity.HasIndex(x => new { x.AccountId, x.BankReference })
            .IsUnique()
            .HasFilter($"\"{nameof(Transaction.BankReference)}\" IS NOT NULL AND \"{nameof(Transaction.Status)}\" <> '{WireNames.Of(TransactionStatus.Deleted)}'");
        entity.HasIndex(x => new { x.OwnerId, x.Counterparty });
    }
}
