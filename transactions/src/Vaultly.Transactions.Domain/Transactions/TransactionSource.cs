namespace Vaultly.Transactions.Domain.Transactions;

public enum TransactionSource
{
    /// <summary>Entered by the user, who may change it.</summary>
    Manual,

    /// <summary>Imported from a bank statement: a record of what happened, so only its category and note change.</summary>
    Statement
}
