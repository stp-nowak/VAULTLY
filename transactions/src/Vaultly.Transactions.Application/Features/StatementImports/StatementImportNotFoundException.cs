namespace Vaultly.Transactions.Application.Features.StatementImports;

public sealed class StatementImportNotFoundException(Guid importId) : Exception($"Import {importId} was not found.");
