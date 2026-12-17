using Vaultly.Core;

namespace Vaultly.Transactions.Domain.StatementImports;

public sealed class StatementImportNotPostedException(StatementImportId importId)
    : DomainException($"Import {importId} is not posted, so it cannot be reverted.");
