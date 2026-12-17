using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <param name="DeclineReason">Why Accounts declined the import, or the last attempt to revert it.</param>
public sealed record StatementImportDto(
    Guid Id,
    Guid AccountId,
    StatementFormat Format,
    DateOnly From,
    DateOnly To,
    int TransactionCount,
    StatementImportStatus Status,
    DeclineReason? DeclineReason,
    DateTimeOffset ImportedAt);
