namespace Vaultly.Transactions.Application.Features.Postings;

public sealed record StartStatementPostingItem(Guid TransactionId, decimal Amount, DateOnly BookedOn);
