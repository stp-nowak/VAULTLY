using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.StatementImports.ImportStatement;

/// <summary>Imports the file's new transactions; returns the import's id. They stay pending until Accounts applies them.</summary>
/// <param name="IncludedLines">Numbers of the possible duplicates to import as well.</param>
public sealed record ImportStatementCommand(
    Guid OwnerId,
    Guid AccountId,
    byte[] File,
    IReadOnlyCollection<int> IncludedLines) : ICommand<Guid>;
