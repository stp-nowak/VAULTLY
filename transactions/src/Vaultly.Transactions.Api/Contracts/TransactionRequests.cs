using System.Text.Json.Serialization;

using Vaultly.Transactions.Domain.Categories;

namespace Vaultly.Transactions.Api.Contracts;

/// <param name="Category">The user's choice, or <c>null</c> to find it automatically.</param>
public sealed record RecordTransactionRequest(
    Guid AccountId,
    decimal Amount,
    DateOnly BookedOn,
    string Description,
    string? Note,
    TransactionCategory? Category);

/// <param name="Category">The user's choice, or <c>null</c> to find it automatically.</param>
public sealed record ChangeTransactionRequest(
    decimal Amount,
    DateOnly BookedOn,
    string Description,
    string? Note,
    TransactionCategory? Category);

/// <param name="ApplyToCounterparty">Also for the counterparty's other transactions, past and future.</param>
public sealed record ChangeCategoryRequest([property: JsonRequired] TransactionCategory Category, bool ApplyToCounterparty);

/// <param name="Note"><c>null</c> or empty removes it.</param>
public sealed record ChangeNoteRequest(string? Note);
