using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Postings.DeclineStatementPosting;

/// <summary>Accounts applied nothing of a step of the import.</summary>
public sealed record DeclineStatementPostingCommand(Guid ImportId, Guid StepId, DeclineReason Reason) : ICommand;
