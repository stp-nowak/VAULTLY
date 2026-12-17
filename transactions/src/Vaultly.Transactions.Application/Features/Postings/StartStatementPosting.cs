using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Postings;

/// <summary>
/// Message to this service's own queue that starts the posting saga for one step of a statement import. Sent through
/// the outbox, so the saga starts only if the step was saved.
/// </summary>
public sealed record StartStatementPosting(
    Guid StepId,
    Guid ImportId,
    Guid AccountId,
    Guid OwnerId,
    PostingStep Step,
    string Currency,
    IReadOnlyList<StartStatementPostingItem> Items);
