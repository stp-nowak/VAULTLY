namespace Vaultly.Transactions.Application.Features.StatementImports;

public enum StatementLineMatch
{
    New,

    /// <summary>The bank's transaction with this number was imported before; never imported again.</summary>
    Duplicate,

    /// <summary>A transaction of the same day and amount exists; imported only if the user says so.</summary>
    PossibleDuplicate
}
