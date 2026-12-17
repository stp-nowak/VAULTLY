using MediatR;

using Vaultly.Core.Messaging;
using Vaultly.Transactions.Application.Features.Postings;
using Vaultly.Transactions.Domain.StatementImports;

namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <summary>Starts the posting saga for an import's step, in the same unit of work as the import.</summary>
public sealed class StatementPostingRequestedHandler(IMessageBus bus) : INotificationHandler<StatementPostingRequested>
{
    public Task Handle(StatementPostingRequested notification, CancellationToken cancellationToken)
        => bus.SendLocalAsync(new StartStatementPosting(
            notification.StepId,
            notification.ImportId.Value,
            notification.AccountId.Value,
            notification.OwnerId.Value,
            notification.Step,
            notification.Currency.Code,
            [.. notification.Items.Select(x => new StartStatementPostingItem(x.TransactionId.Value, x.Amount, x.BookedOn))]));
}
