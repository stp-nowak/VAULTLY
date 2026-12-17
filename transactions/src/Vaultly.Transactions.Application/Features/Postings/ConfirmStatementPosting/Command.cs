using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.Postings.ConfirmStatementPosting;

/// <summary>Accounts applied a step of the import.</summary>
public sealed record ConfirmStatementPostingCommand(Guid ImportId, Guid StepId) : ICommand;
