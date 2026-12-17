using NUnit.Framework;

using Vaultly.Core;
using Vaultly.Core.Amounts;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Domain.Transactions.Exceptions;

namespace Vaultly.Transactions.Domain.Tests;

[TestFixture]
public sealed class StatementImportTests
{
    private static readonly DateOnly Day = new(2026, 11, 20);

    [Test]
    public void Start_AddsEveryLine_WaitingForOneCommonStep()
    {
        var (import, transactions) = Started();

        var requested = (StatementPostingRequested)import.DomainEvents.Single();
        Assert.Multiple(() =>
        {
            Assert.That((import.From, import.To, import.TransactionCount), Is.EqualTo((Day, Day.AddDays(3), 2)));
            Assert.That(import.Status, Is.EqualTo(StatementImportStatus.Pending));
            Assert.That(transactions.Select(x => x.PendingStepId), Is.All.EqualTo(import.PendingStepId));
            Assert.That(transactions.Select(x => x.Source), Is.All.EqualTo(TransactionSource.Statement));
            Assert.That(transactions.SelectMany(x => x.DomainEvents), Is.Empty);
            Assert.That(requested.Step, Is.EqualTo(PostingStep.Record));
            Assert.That(requested.Items.Select(x => x.TransactionId), Is.EqualTo(transactions.Select(x => x.Id)));
        });
    }

    [Test]
    public void Confirmed_PostsTheImportAndItsTransactions()
    {
        var (import, transactions) = Posted();

        Assert.Multiple(() =>
        {
            Assert.That(import.Status, Is.EqualTo(StatementImportStatus.Posted));
            Assert.That(transactions.Select(x => x.Status), Is.All.EqualTo(TransactionStatus.Posted));
        });
    }

    [Test]
    public void Declined_RejectsTheImport_AndLeavesNoTransactions()
    {
        var (import, transactions) = Started();

        import.Decline(import.PendingStepId!.Value, DeclineReason.AccountClosed, transactions);

        Assert.Multiple(() =>
        {
            Assert.That(import.Status, Is.EqualTo(StatementImportStatus.Rejected));
            Assert.That(import.DeclineReason, Is.EqualTo(DeclineReason.AccountClosed));
            Assert.That(transactions.Select(x => x.Status), Is.All.EqualTo(TransactionStatus.Deleted));
        });
    }

    [Test]
    public void Reverted_TakesAllTransactionsOff()
    {
        var (import, transactions) = Posted();

        import.Revert(transactions);
        import.ConfirmPosting(import.PendingStepId!.Value, transactions);

        Assert.Multiple(() =>
        {
            Assert.That(import.Status, Is.EqualTo(StatementImportStatus.Reverted));
            Assert.That(transactions.Select(x => x.Status), Is.All.EqualTo(TransactionStatus.Deleted));
        });
    }

    [Test]
    public void DeclinedRevert_IsUndone()
    {
        var (import, transactions) = Posted();

        import.Revert(transactions);
        import.Decline(import.PendingStepId!.Value, DeclineReason.AccountClosed, transactions);

        Assert.Multiple(() =>
        {
            Assert.That(import.Status, Is.EqualTo(StatementImportStatus.Posted));
            Assert.That(transactions.Select(x => x.Status), Is.All.EqualTo(TransactionStatus.Posted));
        });
    }

    [Test]
    public void Revert_IsPossibleOnlyOncePosted_AndOnlyOnce()
    {
        var (pending, transactions) = Started();
        var (reverting, posted) = Posted();
        reverting.Revert(posted);

        Assert.Multiple(() =>
        {
            Assert.Throws<StatementImportNotPostedException>(() => pending.Revert(transactions));
            Assert.Throws<StatementImportNotPostedException>(() => reverting.Revert(posted));
        });
    }

    [Test]
    public void AnAnswerToAnotherStep_IsIgnored()
    {
        var (import, transactions) = Started();

        import.ConfirmPosting(Guid.NewGuid(), transactions);
        import.Decline(Guid.NewGuid(), DeclineReason.AccountClosed, transactions);

        Assert.That(import.Status, Is.EqualTo(StatementImportStatus.Pending));
    }

    [Test]
    public void AnImportedTransaction_TakesOnlyACategoryAndANote()
    {
        var transaction = Posted().Transactions[0];

        transaction.ChangeNote(TransactionNote.From("For the trip"));

        Assert.Multiple(() =>
        {
            Assert.That(transaction.Note?.Value, Is.EqualTo("For the trip"));
            Assert.Throws<ImportedTransactionException>(
                () => transaction.Change(transaction.Amount, transaction.BookedOn, transaction.Description, null));
            Assert.Throws<ImportedTransactionException>(() => transaction.Delete());
            Assert.That(transaction.Status, Is.EqualTo(TransactionStatus.Posted));
        });
    }

    [Test]
    public void AClosedAccountOrNoLines_CannotBeImported()
    {
        var closed = OpenAccount();
        closed.ApplyClosed(2);

        Assert.Multiple(() =>
        {
            Assert.Throws<AccountClosedException>(() => StatementImport.Start(closed, StatementFormat.Ing, [Line(1, Day)], DateTimeOffset.UnixEpoch));
            Assert.Throws<InvalidValueException>(() => StatementImport.Start(OpenAccount(), StatementFormat.Ing, [], DateTimeOffset.UnixEpoch));
        });
    }

    private static (StatementImport Import, IReadOnlyList<Transaction> Transactions) Started()
        => StatementImport.Start(OpenAccount(), StatementFormat.Ing, [Line(2, Day.AddDays(3)), Line(3, Day)], DateTimeOffset.UnixEpoch);

    private static (StatementImport Import, IReadOnlyList<Transaction> Transactions) Posted()
    {
        var (import, transactions) = Started();
        import.ConfirmPosting(import.PendingStepId!.Value, transactions);
        return (import, transactions);
    }

    private static Account OpenAccount() => Account.Opened(new AccountId(Guid.NewGuid()), new OwnerId(Guid.NewGuid()), new Currency("PLN"), 1);

    private static StatementLine Line(int number, DateOnly day)
        => new(number, day, day, -50m, new TransactionDescription("Shop"), null, null, new BankReference($"REF-{number}"));
}
