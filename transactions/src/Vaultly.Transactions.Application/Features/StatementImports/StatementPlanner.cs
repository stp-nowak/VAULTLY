using Vaultly.Transactions.Application.Features.Categories;
using Vaultly.Transactions.Application.Features.Transactions.RecordTransaction;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <summary>Works out what importing a file would do, the same way for the preview and for the import itself.</summary>
public sealed class StatementPlanner(
    IEnumerable<IStatementParser> parsers,
    IStatementImportReadService readService,
    AutomaticCategories automaticCategories)
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxTransactions = 5000;

    public async Task<StatementPlan> PlanAsync(OwnerId ownerId, AccountId accountId, byte[] file, CancellationToken cancellationToken)
    {
        var account = await readService.GetAccountAsync(accountId, ownerId, cancellationToken)
                      ?? throw new AccountNotFoundException(accountId.Value);
        if (account.IsClosed || account.Currency is not { } currency)
        {
            throw new AccountClosedException(accountId);
        }

        var (parser, statement) = Read(file);
        var inCurrency = statement.Lines.ToLookup(x => string.Equals(x.Currency, currency.Code, StringComparison.OrdinalIgnoreCase));

        return new StatementPlan(
            parser.Format,
            currency,
            await PlanLinesAsync(ownerId, accountId, [.. inCurrency[true].Select(x => x.Line)], cancellationToken),
            [
                .. statement.InvalidLines
                    .Concat(inCurrency[false].Select(x => new InvalidLineDto(x.Line.LineNumber, StatementLineProblem.CurrencyMismatch)))
                    .OrderBy(x => x.LineNumber)
            ],
            statement.HoldCount,
            statement.ClosingBalance);
    }

    private (IStatementParser Parser, ParsedStatement Statement) Read(byte[] file)
    {
        if (file.Length > MaxFileBytes)
        {
            throw new InvalidStatementException(InvalidStatementReason.TooLarge);
        }

        foreach (var parser in parsers)
        {
            if (parser.Parse(file) is { } statement)
            {
                return statement.Lines.Count <= MaxTransactions
                    ? (parser, statement)
                    : throw new InvalidStatementException(InvalidStatementReason.TooManyTransactions);
            }
        }

        throw new InvalidStatementException(InvalidStatementReason.UnknownFormat);
    }

    private async Task<IReadOnlyList<PlannedLine>> PlanLinesAsync(
        OwnerId ownerId, AccountId accountId, IReadOnlyList<StatementLine> lines, CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
        {
            return [];
        }

        var days = lines.SelectMany(line => new[] { line.BookedOn, line.TransactedOn }).ToList();
        var duplicates = new DuplicateFinder(
            await readService.GetTransactionsAsync(accountId, ownerId, days.Min(), days.Max(), cancellationToken));
        var categories = await automaticCategories.ForOwnerAsync(ownerId, cancellationToken);

        return
        [
            .. lines.Select(line => new PlannedLine(
                line,
                duplicates.Match(line),
                categories.Find(line.Description, line.Title, line.CounterpartyAccount, line.Amount)))
        ];
    }
}
