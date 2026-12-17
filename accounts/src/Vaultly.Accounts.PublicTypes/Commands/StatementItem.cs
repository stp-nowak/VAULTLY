namespace Vaultly.Accounts.PublicTypes.Commands;

/// <summary>One transaction of a statement; the amount is signed, in the statement's currency.</summary>
public sealed record StatementItem(Guid TransactionId, decimal Amount, DateOnly BookedOn);
