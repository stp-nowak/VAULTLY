using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Application.Features.Transactions;
using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Categories.ChangeCategory;

public sealed class ChangeCategoryHandler(
    ITransactionRepository transactions,
    ICounterpartyCategoryRepository counterpartyCategories,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangeCategoryCommand>
{
    public async Task Handle(ChangeCategoryCommand request, CancellationToken cancellationToken)
    {
        var transaction = await transactions.GetAsync(new TransactionId(request.TransactionId), new OwnerId(request.OwnerId), cancellationToken)
                          ?? throw new TransactionNotFoundException(request.TransactionId);

        transaction.ChooseCategory(request.Category);
        if (request.ApplyToCounterparty)
        {
            await ApplyToCounterpartyAsync(transaction, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyToCounterpartyAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        var counterparty = transaction.Counterparty ?? Counterparty.Of(transaction.Description);
        var remembered = await counterpartyCategories.GetAsync(transaction.OwnerId, counterparty, cancellationToken);
        if (remembered is null)
        {
            counterpartyCategories.Add(CounterpartyCategory.Remember(transaction.OwnerId, counterparty, transaction.Category));
        }
        else
        {
            remembered.Change(transaction.Category);
        }

        foreach (var other in await transactions.GetWithCounterpartyAsync(transaction.OwnerId, counterparty, cancellationToken))
        {
            other.Categorize(transaction.Category);
        }
    }
}
