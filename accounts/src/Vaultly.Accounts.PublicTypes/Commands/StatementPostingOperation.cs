namespace Vaultly.Accounts.PublicTypes.Commands;

public enum StatementPostingOperation
{
    Record,

    /// <summary>Takes a recorded statement off the account again.</summary>
    Revert
}
