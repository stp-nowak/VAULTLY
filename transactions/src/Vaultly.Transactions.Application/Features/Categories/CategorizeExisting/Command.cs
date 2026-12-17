using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.Categories.CategorizeExisting;

/// <summary>Categorizes up to <paramref name="Limit"/> transactions recorded before categories; returns how many it did.</summary>
public sealed record CategorizeExistingCommand(int Limit) : ICommand<int>;
