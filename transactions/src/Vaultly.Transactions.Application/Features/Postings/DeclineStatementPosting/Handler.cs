using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.Postings.DeclineStatementPosting;

public sealed class DeclineStatementPostingHandler(
    IStatementImportRepository imports,
    ITransactionRepository transactions,
    IUnitOfWork unitOfWork) : ICommandHandler<DeclineStatementPostingCommand>
{
    public async Task Handle(DeclineStatementPostingCommand request, CancellationToken cancellationToken)
    {
        var import = await imports.GetAsync(new StatementImportId(request.ImportId), cancellationToken);
        if (import is null)
        {
            return;
        }

        import.Decline(request.StepId, request.Reason, await transactions.GetOfImportAsync(import.Id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
