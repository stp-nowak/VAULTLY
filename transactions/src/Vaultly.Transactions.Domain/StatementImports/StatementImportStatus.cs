namespace Vaultly.Transactions.Domain.StatementImports;

public enum StatementImportStatus
{
    /// <summary>Waits for Accounts to apply its transactions.</summary>
    Pending,
    Posted,

    /// <summary>Accounts declined it; its transactions were discarded.</summary>
    Rejected,

    /// <summary>Waits for Accounts to take its transactions off again.</summary>
    Reverting,
    Reverted
}
