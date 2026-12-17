using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports;

public sealed record PlannedLine(StatementLine Line, StatementLineMatch Match, TransactionCategory Category);
