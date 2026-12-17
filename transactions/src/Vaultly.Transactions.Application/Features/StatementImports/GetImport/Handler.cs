using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports.GetImport;

public sealed class GetImportHandler(IStatementImportReadService readService) : IQueryHandler<GetImportQuery, StatementImportDto>
{
    public async Task<StatementImportDto> Handle(GetImportQuery request, CancellationToken cancellationToken)
        => await readService.GetImportAsync(new StatementImportId(request.ImportId), new OwnerId(request.OwnerId), cancellationToken)
           ?? throw new StatementImportNotFoundException(request.ImportId);
}
