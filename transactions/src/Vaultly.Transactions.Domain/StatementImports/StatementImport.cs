using Vaultly.Core;
using Vaultly.Core.Amounts;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.StatementImports;

/// <summary>
/// The transactions added from one bank statement. Accounts applies them all or none, and the user can only take them
/// off again together. The import and its transactions always take the same step.
/// </summary>
public sealed class StatementImport : AggregateRoot
{
    private StatementImport()
    {
    }

    public StatementImportId Id { get; private set; }

    public OwnerId OwnerId { get; private set; }

    public AccountId AccountId { get; private set; }

    public Currency Currency { get; private set; } = null!;

    public StatementFormat Format { get; private set; }

    /// <summary>The first day of the imported transactions.</summary>
    public DateOnly From { get; private set; }

    public DateOnly To { get; private set; }

    public int TransactionCount { get; private set; }

    public StatementImportStatus Status { get; private set; }

    public Guid? PendingStepId { get; private set; }

    /// <summary>Why Accounts declined the last step, if it did.</summary>
    public DeclineReason? DeclineReason { get; private set; }

    public DateTimeOffset ImportedAt { get; private set; }

    public int Version { get; private set; }

    /// <summary>Imports the lines as transactions of the account.</summary>
    public static (StatementImport Import, IReadOnlyList<Transaction> Transactions) Start(
        Account account,
        StatementFormat format,
        IReadOnlyCollection<StatementLine> lines,
        DateTimeOffset now)
    {
        if (account.IsClosed || account.Currency is null)
        {
            throw new AccountClosedException(account.Id);
        }

        if (lines.Count == 0)
        {
            throw new InvalidValueException("The statement has no transactions to import.");
        }

        var import = new StatementImport
        {
            Id = StatementImportId.New(),
            OwnerId = account.OwnerId,
            AccountId = account.Id,
            Currency = account.Currency,
            Format = format,
            From = lines.Min(line => line.BookedOn),
            To = lines.Max(line => line.BookedOn),
            TransactionCount = lines.Count,
            ImportedAt = now
        };

        var stepId = Guid.NewGuid();
        var transactions = lines.Select(line => Transaction.Import(account, import.Id, line, stepId, now)).ToList();
        import.StartStep(StatementImportStatus.Pending, PostingStep.Record, stepId, transactions);
        return (import, transactions);
    }

    /// <summary>Takes the import's transactions off the account again.</summary>
    /// <param name="transactions">All transactions of the import.</param>
    public void Revert(IReadOnlyCollection<Transaction> transactions)
    {
        if (Status != StatementImportStatus.Posted)
        {
            throw new StatementImportNotPostedException(Id);
        }

        var stepId = Guid.NewGuid();
        foreach (var transaction in transactions)
        {
            transaction.StartRevertingImport(stepId);
        }

        StartStep(StatementImportStatus.Reverting, PostingStep.Delete, stepId, transactions);
    }

    /// <summary>Accounts applied the step; an answer to another step is ignored.</summary>
    public void ConfirmPosting(Guid stepId, IReadOnlyCollection<Transaction> transactions)
    {
        if (PendingStepId != stepId)
        {
            return;
        }

        foreach (var transaction in transactions)
        {
            transaction.ConfirmPosting(stepId);
        }

        FinishStep(Status == StatementImportStatus.Reverting ? StatementImportStatus.Reverted : StatementImportStatus.Posted, null);
    }

    /// <summary>
    /// Accounts declined the step: a new import is rejected and its transactions are discarded, a revert is undone. An
    /// answer to another step is ignored.
    /// </summary>
    public void Decline(Guid stepId, DeclineReason reason, IReadOnlyCollection<Transaction> transactions)
    {
        if (PendingStepId != stepId)
        {
            return;
        }

        foreach (var transaction in transactions)
        {
            transaction.Decline(stepId, reason);
            transaction.DiscardRejectedImport();
        }

        FinishStep(Status == StatementImportStatus.Reverting ? StatementImportStatus.Posted : StatementImportStatus.Rejected, reason);
    }

    private void StartStep(StatementImportStatus status, PostingStep step, Guid stepId, IReadOnlyCollection<Transaction> transactions)
    {
        Status = status;
        PendingStepId = stepId;
        DeclineReason = null;
        Version++;
        RaiseDomainEvent(new StatementPostingRequested(
            Id,
            stepId,
            step,
            AccountId,
            OwnerId,
            Currency,
            [.. transactions.Select(x => new StatementPostingItem(x.Id, x.Amount, x.BookedOn))]));
    }

    private void FinishStep(StatementImportStatus status, DeclineReason? reason)
    {
        Status = status;
        PendingStepId = null;
        DeclineReason = reason;
        Version++;
    }
}
