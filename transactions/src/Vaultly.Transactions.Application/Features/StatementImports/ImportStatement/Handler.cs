using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Transactions.Application.Features.Transactions.RecordTransaction;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports.ImportStatement;

public sealed class ImportStatementHandler(
    StatementPlanner planner,
    IAccountRepository accounts,
    IStatementImportRepository imports,
    ITransactionRepository transactions,
    IUnitOfWork unitOfWork,
    TimeProvider time) : ICommandHandler<ImportStatementCommand, Guid>
{
    public async Task<Guid> Handle(ImportStatementCommand request, CancellationToken cancellationToken)
    {
        var accountId = new AccountId(request.AccountId);
        var plan = await planner.PlanAsync(new OwnerId(request.OwnerId), accountId, request.File, cancellationToken);
        var included = request.IncludedLines.ToHashSet();
        var wanted = plan.Lines
            .Where(x => x.Match == StatementLineMatch.New
                        || (x.Match == StatementLineMatch.PossibleDuplicate && included.Contains(x.Line.LineNumber)))
            .ToList();
        if (wanted.Count == 0)
        {
            throw new InvalidStatementException(InvalidStatementReason.NothingToImport);
        }

        var account = await accounts.GetAsync(accountId, cancellationToken) ?? throw new AccountNotFoundException(request.AccountId);
        var (import, imported) = StatementImport.Start(account, plan.Format, [.. wanted.Select(x => x.Line)], time.GetUtcNow());
        foreach (var (transaction, planned) in imported.Zip(wanted))
        {
            transaction.Categorize(planned.Category);
        }

        imports.Add(import);
        transactions.AddRange(imported);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return import.Id.Value;
    }
}
