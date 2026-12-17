using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Transactions;

/// <param name="TransactedOn">When it happened according to the bank; <c>null</c> for one the user entered.</param>
/// <param name="Title">The bank's title; <c>null</c> for one the user entered.</param>
public sealed record TransactionDto(
    Guid Id,
    Guid AccountId,
    TransactionSource Source,
    decimal Amount,
    string Currency,
    DateOnly BookedOn,
    DateOnly? TransactedOn,
    string Description,
    string? Title,
    string? Note,
    TransactionCategory Category,
    CategorySource CategorySource,
    TransactionStatus Status,
    PostingStep? PendingStep,
    DeclineReason? DeclineReason,
    DateTimeOffset RecordedAt);
