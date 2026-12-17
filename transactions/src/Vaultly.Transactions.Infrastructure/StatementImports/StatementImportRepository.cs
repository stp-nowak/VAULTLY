using Microsoft.EntityFrameworkCore;

using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Infrastructure.Persistence;

namespace Vaultly.Transactions.Infrastructure.StatementImports;

public sealed class StatementImportRepository(TransactionsDbContext dbContext) : IStatementImportRepository
{
    public void Add(StatementImport import) => dbContext.StatementImports.Add(import);

    public Task<StatementImport?> GetAsync(StatementImportId importId, OwnerId ownerId, CancellationToken cancellationToken)
        => dbContext.StatementImports.SingleOrDefaultAsync(x => x.Id == importId && x.OwnerId == ownerId, cancellationToken);

    public Task<StatementImport?> GetAsync(StatementImportId importId, CancellationToken cancellationToken)
        => dbContext.StatementImports.SingleOrDefaultAsync(x => x.Id == importId, cancellationToken);
}
