namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <summary>A line of the file that cannot be imported and is left out.</summary>
public sealed record InvalidLineDto(int LineNumber, StatementLineProblem Problem);
