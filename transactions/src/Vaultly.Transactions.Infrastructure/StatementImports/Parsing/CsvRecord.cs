namespace Vaultly.Transactions.Infrastructure.StatementImports.Parsing;

/// <param name="LineNumber">The line of the file the record starts on, counted from 1.</param>
internal sealed record CsvRecord(int LineNumber, IReadOnlyList<string> Fields)
{
    public bool IsBlank => Fields.All(string.IsNullOrWhiteSpace);
}
