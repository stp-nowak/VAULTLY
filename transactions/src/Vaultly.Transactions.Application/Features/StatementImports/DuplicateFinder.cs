using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <summary>
/// Compares statement lines with the account's transactions. The bank's number decides; a transaction without one can
/// only be recognized by day and amount, and each accounts for one line at most.
/// </summary>
public sealed class DuplicateFinder
{
    private readonly HashSet<BankReference> _references;
    private readonly Dictionary<(DateOnly Day, decimal Amount), int> _withoutReference;

    public DuplicateFinder(IReadOnlyCollection<ExistingTransaction> existing)
    {
        _references = [.. existing.Select(x => x.Reference).OfType<BankReference>()];
        _withoutReference = existing
            .Where(x => x.Reference is null)
            .CountBy(x => (x.BookedOn, x.Amount))
            .ToDictionary();
    }

    public StatementLineMatch Match(StatementLine line)
    {
        if (line.Reference is { } reference && !_references.Add(reference))
        {
            return StatementLineMatch.Duplicate;
        }

        return Take((line.BookedOn, line.Amount)) || Take((line.TransactedOn, line.Amount))
            ? StatementLineMatch.PossibleDuplicate
            : StatementLineMatch.New;
    }

    private bool Take((DateOnly Day, decimal Amount) key)
    {
        if (_withoutReference.GetValueOrDefault(key) == 0)
        {
            return false;
        }

        _withoutReference[key]--;
        return true;
    }
}
