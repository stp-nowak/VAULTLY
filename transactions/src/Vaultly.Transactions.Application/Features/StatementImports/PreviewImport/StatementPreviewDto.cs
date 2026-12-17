using Vaultly.Transactions.Domain.StatementImports;

namespace Vaultly.Transactions.Application.Features.StatementImports.PreviewImport;

/// <param name="HoldCount">Amounts only blocked so far, left out until a later statement has them booked.</param>
/// <param name="ClosingBalance">The balance after the newest transaction according to the bank.</param>
public sealed record StatementPreviewDto(
    StatementFormat Format,
    string Currency,
    IReadOnlyList<StatementPreviewLineDto> Lines,
    IReadOnlyList<InvalidLineDto> InvalidLines,
    int HoldCount,
    decimal? ClosingBalance);
