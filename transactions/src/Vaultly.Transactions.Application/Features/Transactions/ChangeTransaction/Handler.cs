using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Application.Features.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Transactions.ChangeTransaction;

public sealed class ChangeTransactionHandler(
    ITransactionRepository transactions,
    AutomaticCategories automaticCategories,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangeTransactionCommand, bool>
{
    public async Task<bool> Handle(ChangeTransactionCommand request, CancellationToken cancellationToken)
    {
        var transaction = await transactions.GetAsync(new TransactionId(request.TransactionId), new OwnerId(request.OwnerId), cancellationToken)
                          ?? throw new TransactionNotFoundException(request.TransactionId);

        var pending = transaction.Change(
            request.Amount,
            request.BookedOn,
            new TransactionDescription(request.Description),
            TransactionNote.From(request.Note));

        if (request.Category is { } chosen)
        {
            transaction.ChooseCategory(chosen);
        }
        else
        {
            transaction.ResetCategory(await automaticCategories.FindAsync(transaction, cancellationToken));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return pending;
    }
}
