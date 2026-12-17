namespace Vaultly.Transactions.Infrastructure.Postings;

/// <summary>Deferred to the saga itself: Accounts has not answered an import's step in time.</summary>
public sealed record StatementPostingTimedOut(Guid StepId);
