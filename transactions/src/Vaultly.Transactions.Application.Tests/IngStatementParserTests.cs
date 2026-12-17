using System.Text;

using NUnit.Framework;

using Vaultly.Transactions.Application.Features.StatementImports;
using Vaultly.Transactions.Infrastructure.StatementImports.Parsing;

namespace Vaultly.Transactions.Application.Tests;

[TestFixture]
public sealed class IngStatementParserTests
{
    private readonly IngStatementParser _parser = new();

    [Test]
    public void ARow_BecomesALine_WithTheBanksData()
    {
        var statement = new IngStatementFile().Row(
            "2026-11-20", "-1 234,56", "  Sklep   \"\"Żółw\"\"  ", "Faktura 7", "REF-1", "11 2222 3333 4444 5555 6666 7777", "2026-11-18", "100,00");

        var parsed = _parser.Parse(statement.ToBytes())!;

        var (line, currency) = parsed.Lines.Single();
        Assert.Multiple(() =>
        {
            Assert.That(line.LineNumber, Is.EqualTo(statement.FirstRow));
            Assert.That(line.BookedOn, Is.EqualTo(new DateOnly(2026, 11, 20)));
            Assert.That(line.TransactedOn, Is.EqualTo(new DateOnly(2026, 11, 18)));
            Assert.That(line.Amount, Is.EqualTo(-1234.56m));
            Assert.That(line.Description.Value, Is.EqualTo("Sklep \"Żółw\""));
            Assert.That(line.Title!.Value, Is.EqualTo("Faktura 7"));
            Assert.That(line.Reference!.Value, Is.EqualTo("REF-1"));
            Assert.That(line.CounterpartyAccount!.Value, Is.EqualTo("11222233334444555566667777"));
            Assert.That(currency, Is.EqualTo("PLN"));
            Assert.That(parsed.ClosingBalance, Is.EqualTo(100m));
        });
    }

    [Test]
    public void Windows1250_IsReadLikeUtf8()
    {
        var statement = new IngStatementFile().Row("2026-11-20", "-5,00", "Żółta łódź");

        var parsed = _parser.Parse(statement.ToBytes(CodePagesEncodingProvider.Instance.GetEncoding(1250)))!;

        Assert.That(parsed.Lines.Single().Line.Description.Value, Is.EqualTo("Żółta łódź"));
    }

    [Test]
    public void WithoutACounterparty_TheTitleDescribesTheTransaction_AndACardNumberIsNoAccount()
    {
        var parsed = _parser.Parse(new IngStatementFile().Row("2026-11-20", "-5,00", title: "Prowizja", account: "123456789012").ToBytes())!;

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Lines.Single().Line.Description.Value, Is.EqualTo("Prowizja"));
            Assert.That(parsed.Lines.Single().Line.CounterpartyAccount, Is.Null);
            Assert.That(parsed.Lines.Single().Line.Reference, Is.Null);
        });
    }

    [Test]
    public void Holds_AreOnlyCounted_AndBrokenRowsReported()
    {
        var statement = new IngStatementFile()
            .Hold("2026-11-21", "-9,99", "Kino")
            .Row("20.11.2026", "-5,00", "Sklep")
            .Row("2026-11-20", "pięć", "Sklep")
            .Row("2026-11-20", "-5,00")
            .Row("2026-11-20", "-5,00", "Sklep", balance: "42,00");

        var parsed = _parser.Parse(statement.ToBytes())!;

        Assert.Multiple(() =>
        {
            Assert.That(parsed.HoldCount, Is.EqualTo(1));
            Assert.That(parsed.Lines, Has.Count.EqualTo(1));
            Assert.That(parsed.ClosingBalance, Is.EqualTo(42m));
            Assert.That(parsed.InvalidLines, Is.EqualTo(new[]
            {
                new InvalidLineDto(statement.FirstRow + 1, StatementLineProblem.InvalidDate),
                new InvalidLineDto(statement.FirstRow + 2, StatementLineProblem.InvalidAmount),
                new InvalidLineDto(statement.FirstRow + 3, StatementLineProblem.MissingDescription)
            }));
        });
    }

    [Test]
    public void SeveralAccounts_AreRefused()
    {
        var statement = new IngStatementFile().Row("2026-11-20", "-5,00", "Sklep");
        statement.Accounts.Add(IngStatementFile.FirstAccount);

        var exception = Assert.Throws<InvalidStatementException>(() => _parser.Parse(statement.ToBytes()));

        Assert.That(exception!.Reason, Is.EqualTo(InvalidStatementReason.SeveralAccounts));
    }

    [TestCase("")]
    [TestCase("date;amount\n2026-11-20;5")]
    [TestCase("\"never closed")]
    public void AnotherFile_IsNotAnIngStatement(string text)
        => Assert.That(_parser.Parse(Encoding.UTF8.GetBytes(text)), Is.Null);
}
