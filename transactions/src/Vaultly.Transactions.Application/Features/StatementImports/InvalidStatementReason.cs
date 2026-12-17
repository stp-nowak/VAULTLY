namespace Vaultly.Transactions.Application.Features.StatementImports;

public enum InvalidStatementReason
{
    /// <summary>No bank's format fits the file.</summary>
    UnknownFormat,
    TooLarge,
    TooManyTransactions,

    /// <summary>The file covers several accounts; import takes one at a time.</summary>
    SeveralAccounts,

    /// <summary>Every transaction is already there or left out.</summary>
    NothingToImport
}
