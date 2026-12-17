using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports.GetImports;

public sealed class GetImportsHandler(IStatementImportReadService readService)
    : IQueryHandler<GetImportsQuery, IReadOnlyList<StatementImportDto>>
{
    public Task<IReadOnlyList<StatementImportDto>> Handle(GetImportsQuery request, CancellationToken cancellationToken)
        => readService.GetImportsAsync(
            new OwnerId(request.OwnerId),
            request.AccountId is { } accountId ? new AccountId(accountId) : null,
            cancellationToken);
}
