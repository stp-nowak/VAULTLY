using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.StatementImports.GetImports;

public sealed record GetImportsQuery(Guid OwnerId, Guid? AccountId) : IQuery<IReadOnlyList<StatementImportDto>>;
