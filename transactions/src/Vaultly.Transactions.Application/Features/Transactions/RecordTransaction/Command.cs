using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Categories;

namespace Vaultly.Transactions.Application.Features.Transactions.RecordTransaction;

/// <summary>Records a transaction on one of the owner's open accounts; returns its id. It stays pending until Accounts
/// applies it to the balance.</summary>
/// <param name="Category">The user's choice, or <c>null</c> to find it automatically.</param>
public sealed record RecordTransactionCommand(
    Guid OwnerId,
    Guid AccountId,
    decimal Amount,
    DateOnly BookedOn,
    string Description,
    string? Note,
    TransactionCategory? Category) : ICommand<Guid>;
