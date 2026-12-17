using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Categories;

namespace Vaultly.Transactions.Application.Features.Categories.ChangeCategory;

/// <summary>
/// Sets the category the user chose. With <paramref name="ApplyToCounterparty"/> it is also remembered for the
/// counterparty and given to its other transactions, except those whose category the user chose themselves.
/// </summary>
public sealed record ChangeCategoryCommand(
    Guid OwnerId,
    Guid TransactionId,
    TransactionCategory Category,
    bool ApplyToCounterparty) : ICommand;
