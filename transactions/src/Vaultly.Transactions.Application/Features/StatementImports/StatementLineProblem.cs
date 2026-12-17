namespace Vaultly.Transactions.Application.Features.StatementImports;

public enum StatementLineProblem
{
    InvalidDate,
    InvalidAmount,
    InvalidReference,
    MissingDescription,

    /// <summary>The line is in another currency than the account.</summary>
    CurrencyMismatch
}
