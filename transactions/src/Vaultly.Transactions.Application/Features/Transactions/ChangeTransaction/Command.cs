using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Categories;

namespace Vaultly.Transactions.Application.Features.Transactions.ChangeTransaction;

/// <summary>Changes a transaction; returns <c>true</c> when the change waits for Accounts (amount or date changed).</summary>
/// <param name="Category">The user's choice, or <c>null</c> to find it automatically.</param>
public sealed record ChangeTransactionCommand(
    Guid OwnerId,
    Guid TransactionId,
    decimal Amount,
    DateOnly BookedOn,
    string Description,
    string? Note,
    TransactionCategory? Category) : ICommand<bool>;
