using Vaultly.Accounts.PublicTypes.Commands;
using Vaultly.Core.Messaging;

namespace Vaultly.Accounts.Application.Features.Postings.PostStatement;

/// <summary>Applies or reverts all transactions of a statement; returns why it was declined, or <c>null</c>.</summary>
public sealed record PostStatementCommand(
    Guid StepId,
    Guid AccountId,
    Guid OwnerId,
    StatementPostingOperation Operation,
    string Currency,
    IReadOnlyList<StatementItem> Items) : ICommand<DeclineReason?>;
