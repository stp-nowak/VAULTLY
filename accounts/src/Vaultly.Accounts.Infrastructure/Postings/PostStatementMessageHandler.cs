using MediatR;

using Rebus.Bus;
using Rebus.Handlers;

using Vaultly.Accounts.Application.Features.Postings.PostStatement;
using Vaultly.Accounts.PublicTypes.Commands;

namespace Vaultly.Accounts.Infrastructure.Postings;

/// <summary>Takes <see cref="PostStatement"/> from the bus and answers the Transactions service.</summary>
public sealed class PostStatementMessageHandler(ISender sender, IBus bus) : IHandleMessages<PostStatement>
{
    public async Task Handle(PostStatement message)
    {
        var declined = await sender.Send(new PostStatementCommand(
            message.StepId,
            message.AccountId,
            message.OwnerId,
            message.Operation,
            message.Currency,
            message.Items));

        await bus.Reply(declined is { } reason
            ? new StatementDeclined(message.StepId, message.ImportId, reason)
            : new StatementPosted(message.StepId, message.ImportId));
    }
}
