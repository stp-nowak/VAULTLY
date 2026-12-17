using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports.RevertImport;

public sealed class RevertImportHandler(
    IStatementImportRepository imports,
    ITransactionRepository transactions,
    IUnitOfWork unitOfWork) : ICommandHandler<RevertImportCommand>
{
    public async Task Handle(RevertImportCommand request, CancellationToken cancellationToken)
    {
        var import = await imports.GetAsync(new StatementImportId(request.ImportId), new OwnerId(request.OwnerId), cancellationToken)
                     ?? throw new StatementImportNotFoundException(request.ImportId);

        import.Revert(await transactions.GetOfImportAsync(import.Id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
