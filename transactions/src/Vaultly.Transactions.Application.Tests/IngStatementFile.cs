using System.Text;

namespace Vaultly.Transactions.Application.Tests;

/// <summary>An invented statement in the layout of ING's CSV file.</summary>
internal sealed class IngStatementFile
{
    public const string FirstAccount = "\"Konto Testowe (PLN)\";;\"11 2222 3333 4444 5555 6666 7777\";";

    private const string Header =
        "\"Data transakcji\";\"Data księgowania\";\"Dane kontrahenta\";\"Tytuł\";\"Nr rachunku\";\"Nazwa banku\";\"Szczegóły\";"
        + "\"Nr transakcji\";\"Kwota transakcji (waluta rachunku)\";\"Waluta\";\"Kwota blokady/zwolnienie blokady\";\"Waluta\";"
        + "\"Kwota płatności w walucie\";\"Waluta\";\"Saldo po transakcji\";\"Waluta\";;;;;";

    private readonly List<string> _rows = [];

    public List<string> Accounts { get; } = [FirstAccount];

    /// <summary>The line number of the first row of the table.</summary>
    public int FirstRow => Accounts.Count + 5;

    public IngStatementFile Row(
        string bookedOn,
        string amount,
        string counterparty = "",
        string title = "",
        string reference = "",
        string account = "",
        string? transactedOn = null,
        string balance = "",
        string currency = "PLN")
        => Raw(
            $"{transactedOn ?? bookedOn};{bookedOn};\"{counterparty}\";\"{title}\";'{account} ';\"Bank\";\"PRZELEW \";'{reference}';"
            + $"{amount};{currency};;;;;{balance};{currency};;;;;");

    public IngStatementFile Hold(string transactedOn, string amount, string counterparty)
        => Raw($"{transactedOn};;\"{counterparty}\";\"Zakup\";'';;;'';;;{amount};PLN;;;;;;;;;");

    public byte[] ToBytes(Encoding? encoding = null) => (encoding ?? Encoding.UTF8).GetBytes(ToString());

    public override string ToString()
        => string.Join('\n', ["\"Lista transakcji\";", "\"Wybrane rachunki:\";", .. Accounts, ";", Header, .. _rows, "\"Dokument ma charakter informacyjny\";"]);

    private IngStatementFile Raw(string row)
    {
        _rows.Add(row);
        return this;
    }
}
