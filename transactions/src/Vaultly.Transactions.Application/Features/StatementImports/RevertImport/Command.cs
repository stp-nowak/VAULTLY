using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.StatementImports.RevertImport;

/// <summary>Takes all transactions of an import off the account again, once Accounts has done so.</summary>
public sealed record RevertImportCommand(Guid OwnerId, Guid ImportId) : ICommand;
