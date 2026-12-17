using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Application.Features.Categories;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Transactions.RecordTransaction;

public sealed class RecordTransactionHandler(
    IAccountRepository accounts,
    ITransactionRepository transactions,
    AutomaticCategories automaticCategories,
    IUnitOfWork unitOfWork,
    TimeProvider time) : ICommandHandler<RecordTransactionCommand, Guid>
{
    public async Task<Guid> Handle(RecordTransactionCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(new AccountId(request.AccountId), cancellationToken);
        if (account is null || account.OwnerId != new OwnerId(request.OwnerId))
        {
            throw new AccountNotFoundException(request.AccountId);
        }

        var transaction = Transaction.Record(
            account,
            request.Amount,
            request.BookedOn,
            new TransactionDescription(request.Description),
            TransactionNote.From(request.Note),
            time.GetUtcNow());

        if (request.Category is { } chosen)
        {
            transaction.ChooseCategory(chosen);
        }
        else
        {
            transaction.Categorize(await automaticCategories.FindAsync(transaction, cancellationToken));
        }

        transactions.Add(transaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return transaction.Id.Value;
    }
}
