using Vaultly.Core.Amounts;
using Vaultly.Transactions.Domain.StatementImports;

namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <summary>What importing a file into an account would do.</summary>
public sealed record StatementPlan(
    StatementFormat Format,
    Currency Currency,
    IReadOnlyList<PlannedLine> Lines,
    IReadOnlyList<InvalidLineDto> InvalidLines,
    int HoldCount,
    decimal? ClosingBalance);
