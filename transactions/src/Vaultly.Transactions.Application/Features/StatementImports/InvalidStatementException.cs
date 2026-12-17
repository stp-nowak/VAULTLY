namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <summary>The whole file cannot be imported.</summary>
public sealed class InvalidStatementException(InvalidStatementReason reason)
    : Exception($"The statement cannot be imported: {reason}.")
{
    public InvalidStatementReason Reason => reason;
}
