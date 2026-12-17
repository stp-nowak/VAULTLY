using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.StatementImports;

public sealed record StatementPostingItem(TransactionId TransactionId, decimal Amount, DateOnly BookedOn);
