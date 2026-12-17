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
        await RememberAsync(transaction, counterparty, cancellationToken);
        if (transaction.CounterpartyAccount is { } account && await BelongsOnlyToAsync(counterparty, transaction.OwnerId, account, cancellationToken))
        {
            await RememberAsync(transaction, Counterparty.Of(account), cancellationToken);
        }

        foreach (var other in await transactions.GetWithCounterpartyAsync(transaction.OwnerId, counterparty, cancellationToken))
        {
            other.Categorize(transaction.Category);
        }
    }

    private async Task RememberAsync(Transaction transaction, Counterparty counterparty, CancellationToken cancellationToken)
    {
        var remembered = await counterpartyCategories.GetAsync(transaction.OwnerId, counterparty, cancellationToken);
        if (remembered is null)
        {
            counterpartyCategories.Add(CounterpartyCategory.Remember(transaction.OwnerId, counterparty, transaction.Category));
        }
        else
        {
            remembered.Change(transaction.Category);
        }
    }

    // Payment operators collect for many shops on one account, so such an account says nothing about the category.
    private async Task<bool> BelongsOnlyToAsync(
        Counterparty counterparty, OwnerId ownerId, CounterpartyAccount account, CancellationToken cancellationToken)
        => (await transactions.GetWithCounterpartyAccountAsync(ownerId, account, cancellationToken))
            .All(x => x.Counterparty == counterparty);
}
