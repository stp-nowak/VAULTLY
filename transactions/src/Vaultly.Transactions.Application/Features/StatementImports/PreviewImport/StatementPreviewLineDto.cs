using Vaultly.Transactions.Domain.Categories;

namespace Vaultly.Transactions.Application.Features.StatementImports.PreviewImport;

public sealed record StatementPreviewLineDto(
    int LineNumber,
    DateOnly BookedOn,
    DateOnly TransactedOn,
    decimal Amount,
    string Description,
    string? Title,
    TransactionCategory Category,
    StatementLineMatch Match);
