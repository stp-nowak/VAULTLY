using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Postings.ConfirmStatementPosting;

public sealed class ConfirmStatementPostingHandler(
    IStatementImportRepository imports,
    ITransactionRepository transactions,
    IUnitOfWork unitOfWork) : ICommandHandler<ConfirmStatementPostingCommand>
{
    public async Task Handle(ConfirmStatementPostingCommand request, CancellationToken cancellationToken)
    {
        var import = await imports.GetAsync(new StatementImportId(request.ImportId), cancellationToken);
        if (import is null)
        {
            return;
        }

        import.ConfirmPosting(request.StepId, await transactions.GetOfImportAsync(import.Id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
