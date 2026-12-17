using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.StatementImports.GetImport;

public sealed record GetImportQuery(Guid OwnerId, Guid ImportId) : IQuery<StatementImportDto>;
