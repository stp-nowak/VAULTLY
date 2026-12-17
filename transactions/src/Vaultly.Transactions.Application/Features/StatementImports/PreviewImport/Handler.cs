using Vaultly.Core.Messaging;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports.PreviewImport;

public sealed class PreviewImportHandler(StatementPlanner planner) : IQueryHandler<PreviewImportQuery, StatementPreviewDto>
{
    public async Task<StatementPreviewDto> Handle(PreviewImportQuery request, CancellationToken cancellationToken)
    {
        var plan = await planner.PlanAsync(
            new OwnerId(request.OwnerId), new AccountId(request.AccountId), request.File, cancellationToken);

        return new StatementPreviewDto(
            plan.Format,
            plan.Currency.Code,
            [
                .. plan.Lines.Select(x => new StatementPreviewLineDto(
                    x.Line.LineNumber,
                    x.Line.BookedOn,
                    x.Line.TransactedOn,
                    x.Line.Amount,
                    x.Line.Description.Value,
                    x.Line.Title?.Value,
                    x.Category,
                    x.Match))
            ],
            plan.InvalidLines,
            plan.HoldCount,
            plan.ClosingBalance);
    }
}
