using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Categories.CategorizeExisting;

public sealed class CategorizeExistingHandler(
    ITransactionRepository transactions,
    AutomaticCategories automaticCategories,
    IUnitOfWork unitOfWork) : ICommandHandler<CategorizeExistingCommand, int>
{
    public async Task<int> Handle(CategorizeExistingCommand request, CancellationToken cancellationToken)
    {
        var uncategorized = await transactions.GetUncategorizedAsync(request.Limit, cancellationToken);
        foreach (var transaction in uncategorized)
        {
            transaction.Categorize(await automaticCategories.FindAsync(transaction, cancellationToken));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return uncategorized.Count;
    }
}
