using Rebus.Sagas;

using Vaultly.Transactions.Application.Features.Postings;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Infrastructure.Postings;

public sealed class StatementPostingSagaData : SagaData
{
    public Guid StepId { get; set; }

    public Guid ImportId { get; set; }

    public Guid AccountId { get; set; }

    public Guid OwnerId { get; set; }

    public PostingStep Step { get; set; }

    public string Currency { get; set; } = "";

    public List<StartStatementPostingItem> Items { get; set; } = [];

    /// <summary>How many times <c>PostStatement</c> was sent for this step.</summary>
    public int Attempts { get; set; }
}
