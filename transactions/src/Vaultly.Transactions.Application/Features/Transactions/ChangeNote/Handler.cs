using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Transactions.ChangeNote;

public sealed class ChangeNoteHandler(ITransactionRepository transactions, IUnitOfWork unitOfWork) : ICommandHandler<ChangeNoteCommand>
{
    public async Task Handle(ChangeNoteCommand request, CancellationToken cancellationToken)
    {
        var transaction = await transactions.GetAsync(new TransactionId(request.TransactionId), new OwnerId(request.OwnerId), cancellationToken)
                          ?? throw new TransactionNotFoundException(request.TransactionId);

        transaction.ChangeNote(TransactionNote.From(request.Note));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
