using Vaultly.Core;
using Vaultly.Core.Amounts;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.StatementImports;

/// <summary>All transactions of an import wait to be applied to the account, or taken off it, in one step.</summary>
public sealed record StatementPostingRequested(
    StatementImportId ImportId,
    Guid StepId,
    PostingStep Step,
    AccountId AccountId,
    OwnerId OwnerId,
    Currency Currency,
    IReadOnlyList<StatementPostingItem> Items) : DomainEvent;
