using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.StatementImports.PreviewImport;

/// <summary>What importing the file into the account would do; nothing is saved.</summary>
public sealed record PreviewImportQuery(Guid OwnerId, Guid AccountId, byte[] File) : IQuery<StatementPreviewDto>;
