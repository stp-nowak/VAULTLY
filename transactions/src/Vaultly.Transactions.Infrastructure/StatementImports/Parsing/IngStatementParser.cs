using System.Globalization;
using System.Text;

using Vaultly.Core.Amounts;
using Vaultly.Transactions.Application.Features.StatementImports;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Infrastructure.StatementImports.Parsing;

/// <summary>
/// The transaction list of ING Bank Śląski's "Moje ING" as CSV: semicolons, Windows-1250, a preamble with the chosen
/// accounts, then one table, newest first. A row with an empty booking date and amount is a hold.
/// </summary>
public sealed class IngStatementParser : IStatementParser
{
    private const string TransactedOnColumn = "Data transakcji";
    private const string BookedOnColumn = "Data księgowania";
    private const string CounterpartyColumn = "Dane kontrahenta";
    private const string TitleColumn = "Tytuł";
    private const string AccountColumn = "Nr rachunku";
    private const string ReferenceColumn = "Nr transakcji";
    private const string AmountColumn = "Kwota transakcji (waluta rachunku)";
    private const string BalanceColumn = "Saldo po transakcji";
    private const string ChosenAccountsHeading = "Wybrane rachunki";
    private const string DayFormat = "yyyy-MM-dd";

    private static readonly string[] Columns =
    [
        TransactedOnColumn, BookedOnColumn, CounterpartyColumn, TitleColumn, AccountColumn, ReferenceColumn, AmountColumn,
        BalanceColumn
    ];

    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly Encoding Windows1250 = CodePagesEncodingProvider.Instance.GetEncoding(1250)
        ?? throw new InvalidOperationException("Windows-1250 is not available.");

    public StatementFormat Format => StatementFormat.Ing;

    public ParsedStatement? Parse(byte[] file)
    {
        var records = CsvReader.Read(Decode(file), ';');
        var header = records.FindIndex(record => Columns.All(column => record.Fields.Any(field => field.Trim() == column)));
        if (header < 0)
        {
            return null;
        }

        if (CountChosenAccounts(records.Take(header)) > 1)
        {
            throw new InvalidStatementException(InvalidStatementReason.SeveralAccounts);
        }

        var table = new Table(records[header]);
        return ReadRows(table, records.Skip(header + 1).Where(table.IsRow));
    }

    private static ParsedStatement ReadRows(Table table, IEnumerable<CsvRecord> rows)
    {
        var lines = new List<ParsedLine>();
        var invalid = new List<InvalidLineDto>();
        var holds = 0;
        decimal? closingBalance = null;

        foreach (var row in rows)
        {
            if (table[row, BookedOnColumn].Length == 0 && table[row, AmountColumn].Length == 0)
            {
                holds++;
                continue;
            }

            var (line, problem) = ReadLine(table, row);
            if (line is null)
            {
                invalid.Add(new InvalidLineDto(row.LineNumber, problem));
                continue;
            }

            lines.Add(new ParsedLine(line, table.CurrencyOf(row)));
            closingBalance ??= ReadAmount(table[row, BalanceColumn]);
        }

        return new ParsedStatement(lines, invalid, holds, closingBalance);
    }

    private static (StatementLine? Line, StatementLineProblem Problem) ReadLine(Table table, CsvRecord row)
    {
        if (ReadDay(table[row, BookedOnColumn]) is not { } bookedOn || ReadDay(table[row, TransactedOnColumn]) is not { } transactedOn)
        {
            return (null, StatementLineProblem.InvalidDate);
        }

        if (ReadAmount(table[row, AmountColumn]) is not { } amount)
        {
            return (null, StatementLineProblem.InvalidAmount);
        }

        var reference = table[row, ReferenceColumn].Trim('\'', ' ');
        if (reference.Length > BankReference.MaxLength)
        {
            return (null, StatementLineProblem.InvalidReference);
        }

        var title = TransactionTitle.From(table[row, TitleColumn]);
        var description = table[row, CounterpartyColumn] is { Length: > 0 } counterparty ? counterparty : title?.Value;
        if (description is null)
        {
            return (null, StatementLineProblem.MissingDescription);
        }

        return (new StatementLine(
            row.LineNumber,
            bookedOn,
            transactedOn,
            amount,
            new TransactionDescription(description[..Math.Min(description.Length, TransactionDescription.MaxLength)]),
            title,
            CounterpartyAccount.From(table[row, AccountColumn]),
            reference.Length > 0 ? new BankReference(reference) : null), default);
    }

    private static int CountChosenAccounts(IEnumerable<CsvRecord> preamble)
        => preamble
            .SkipWhile(record => !record.Fields[0].StartsWith(ChosenAccountsHeading, StringComparison.OrdinalIgnoreCase))
            .Skip(1)
            .TakeWhile(record => !record.IsBlank)
            .Count();

    private static string Decode(byte[] file)
    {
        try
        {
            return Utf8.GetString(file).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Windows1250.GetString(file);
        }
    }

    private static DateOnly? ReadDay(string text)
        => DateOnly.TryParseExact(text, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static decimal? ReadAmount(string text)
    {
        var digits = string.Concat(text.Where(character => !char.IsWhiteSpace(character))).Replace(',', '.');
        return decimal.TryParse(digits, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
               && decimal.Round(amount, Money.Scale) == amount
            ? amount
            : null;
    }

    private sealed class Table(CsvRecord header)
    {
        private readonly Dictionary<string, int> _positions = Columns.ToDictionary(
            column => column,
            column => header.Fields.Select(field => field.Trim()).ToList().IndexOf(column));

        /// <summary>The field without surrounding and repeated spaces.</summary>
        public string this[CsvRecord row, string column] => FieldAt(row, _positions[column]);

        // Each amount is followed by a column named "Waluta" with its currency.
        public string CurrencyOf(CsvRecord row) => FieldAt(row, _positions[AmountColumn] + 1);

        // Rows of the table are as wide as its header; the notes below it are not.
        public bool IsRow(CsvRecord record) => !record.IsBlank && record.Fields.Count > _positions.Values.Max();

        private static string FieldAt(CsvRecord row, int position)
            => string.Join(' ', row.Fields[position].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
