namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <param name="HoldCount">Amounts only blocked so far; they appear in a later statement once booked.</param>
/// <param name="ClosingBalance">The balance after the newest booked transaction, when the file has it.</param>
public sealed record ParsedStatement(
    IReadOnlyList<ParsedLine> Lines,
    IReadOnlyList<InvalidLineDto> InvalidLines,
    int HoldCount,
    decimal? ClosingBalance);
