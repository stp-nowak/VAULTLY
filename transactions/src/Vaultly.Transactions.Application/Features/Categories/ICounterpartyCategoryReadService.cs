using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Categories;

public interface ICounterpartyCategoryReadService
{
    /// <summary>The categories the owner decided on, by counterparty.</summary>
    Task<IReadOnlyDictionary<Counterparty, TransactionCategory>> GetOfOwnerAsync(OwnerId ownerId, CancellationToken cancellationToken);
}
