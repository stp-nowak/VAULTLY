using MediatR;

using Microsoft.Extensions.Logging;

using Rebus.Bus;
using Rebus.Handlers;
using Rebus.Sagas;

using Vaultly.Accounts.PublicTypes.Commands;
using Vaultly.Transactions.Application.Features.Postings;
using Vaultly.Transactions.Application.Features.Postings.ConfirmStatementPosting;
using Vaultly.Transactions.Application.Features.Postings.DeclineStatementPosting;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Infrastructure.Postings;

/// <summary>
/// Like <see cref="TransactionPostingSaga"/> for a statement import: Accounts applies all its transactions in one step
/// (<see cref="PostStatement"/>) or none.
/// </summary>
public sealed class StatementPostingSaga(IBus bus, ISender sender, ILogger<StatementPostingSaga> logger)
    : Saga<StatementPostingSagaData>,
        IAmInitiatedBy<StartStatementPosting>,
        IHandleMessages<StatementPosted>,
        IHandleMessages<StatementDeclined>,
        IHandleMessages<StatementPostingTimedOut>
{
    protected override void CorrelateMessages(ICorrelationConfig<StatementPostingSagaData> config)
    {
        config.Correlate<StartStatementPosting>(message => message.StepId, data => data.StepId);
        config.Correlate<StatementPosted>(message => message.StepId, data => data.StepId);
        config.Correlate<StatementDeclined>(message => message.StepId, data => data.StepId);
        config.Correlate<StatementPostingTimedOut>(message => message.StepId, data => data.StepId);
    }

    public async Task Handle(StartStatementPosting message)
    {
        if (!IsNew)
        {
            return;
        }

        Data.ImportId = message.ImportId;
        Data.AccountId = message.AccountId;
        Data.OwnerId = message.OwnerId;
        Data.Step = message.Step;
        Data.Currency = message.Currency;
        Data.Items = [.. message.Items];
        await SendToAccountsAsync();
    }

    public async Task Handle(StatementPosted message)
    {
        await sender.Send(new ConfirmStatementPostingCommand(message.ImportId, message.StepId));
        MarkAsComplete();
    }

    public async Task Handle(StatementDeclined message)
    {
        await sender.Send(new DeclineStatementPostingCommand(message.ImportId, message.StepId, message.Reason.ToDomain()));
        MarkAsComplete();
    }

    public async Task Handle(StatementPostingTimedOut message)
    {
        if (Data.Attempts >= TransactionPostingSaga.MaxAttempts)
        {
            logger.LogError(
                "Accounts answered none of {Attempts} requests to post step {StepId} of import {ImportId}; it stays pending",
                Data.Attempts, Data.StepId, Data.ImportId);
            return;
        }

        await SendToAccountsAsync();
    }

    private async Task SendToAccountsAsync()
    {
        Data.Attempts++;
        await bus.Send(new PostStatement(
            Data.StepId,
            Data.ImportId,
            Data.AccountId,
            Data.OwnerId,
            ToContract(Data.Step),
            Data.Currency,
            [.. Data.Items.Select(item => new StatementItem(item.TransactionId, item.Amount, item.BookedOn))]));
        await bus.DeferLocal(TransactionPostingSaga.AnswerTimeout, new StatementPostingTimedOut(Data.StepId));
    }

    private static StatementPostingOperation ToContract(PostingStep step) => step switch
    {
        PostingStep.Record => StatementPostingOperation.Record,
        PostingStep.Delete => StatementPostingOperation.Revert,
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, null)
    };
}
