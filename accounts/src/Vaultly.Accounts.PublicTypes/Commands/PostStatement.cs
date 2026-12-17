namespace Vaultly.Accounts.PublicTypes.Commands;

/// <summary>
/// Asks Accounts to apply all transactions of an imported statement at once, or to take them off again. Those booked
/// after the day the account was opened change its balance; earlier ones only extend its history: the balance stays and
/// the opening balance moves. Accounts answers with <see cref="StatementPosted"/> or <see cref="StatementDeclined"/>
/// carrying the same <paramref name="StepId"/>; sending the same step again only repeats the answer.
/// </summary>
public sealed record PostStatement(
    Guid StepId,
    Guid ImportId,
    Guid AccountId,
    Guid OwnerId,
    StatementPostingOperation Operation,
    string Currency,
    IReadOnlyList<StatementItem> Items);
