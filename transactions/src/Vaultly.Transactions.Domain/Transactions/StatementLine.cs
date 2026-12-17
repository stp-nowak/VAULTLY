namespace Vaultly.Transactions.Domain.Transactions;

/// <summary>One booked transaction of a bank statement.</summary>
/// <param name="TransactedOn">When it happened, e.g. the day of a card payment; it may be booked later.</param>
/// <param name="Amount">Signed: money spent is negative.</param>
public sealed record StatementLine(
    int LineNumber,
    DateOnly BookedOn,
    DateOnly TransactedOn,
    decimal Amount,
    TransactionDescription Description,
    TransactionTitle? Title,
    CounterpartyAccount? CounterpartyAccount,
    BankReference? Reference);
