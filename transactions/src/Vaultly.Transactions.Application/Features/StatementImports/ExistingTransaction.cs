using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports;

public sealed record ExistingTransaction(DateOnly BookedOn, decimal Amount, BankReference? Reference);
