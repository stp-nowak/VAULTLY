using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using MediatR;

using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using Vaultly.Transactions.Application.Features.Accounts.TrackAccountClosed;
using Vaultly.Transactions.Application.Features.Accounts.TrackAccountOpened;
using Vaultly.Transactions.Application.Features.Postings;
using Vaultly.Transactions.Application.Features.Postings.ConfirmStatementPosting;
using Vaultly.Transactions.Application.Features.Postings.DeclineStatementPosting;
using Vaultly.Transactions.Application.Features.StatementImports;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Tests;

[TestFixture]
public sealed class StatementImportsApiTests
{
    private const string OwnAccount = "11222233334444555566667777";

    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AccountId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private TransactionsApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        _factory = new TransactionsApiFactory();
        _client = _factory.ClientFor(UserId);
        await SendAsync(new TrackAccountOpenedCommand(AccountId, UserId, "PLN", 1));
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Preview_ShowsEveryLine_AndSavesNothing()
    {
        var file = new IngStatementFile()
            .Hold("2026-11-21", "-9,99", "Kino")
            .Row("2026-11-20", "-25,00", "BLIK", "Biedronka 12", "A", balance: "75,00")
            .Row("2026-11-19", "-5,00", "Hotel", currency: "EUR")
            .Row("2026-11-18", "x", "Sklep");

        var preview = await ReadAsync(await PreviewAsync(file));

        var line = preview.GetProperty("lines").EnumerateArray().Single();
        Assert.Multiple(async () =>
        {
            Assert.That(preview.GetProperty("format").GetString(), Is.EqualTo("ing"));
            Assert.That(preview.GetProperty("holdCount").GetInt32(), Is.EqualTo(1));
            Assert.That(preview.GetProperty("closingBalance").GetDecimal(), Is.EqualTo(75m));
            Assert.That(line.GetProperty("match").GetString(), Is.EqualTo("new"));
            Assert.That(line.GetProperty("category").GetString(), Is.EqualTo("groceries"));
            Assert.That(line.GetProperty("title").GetString(), Is.EqualTo("Biedronka 12"));
            Assert.That(preview.GetProperty("invalidLines").EnumerateArray().Select(x => x.GetProperty("problem").GetString()),
                Is.EqualTo(new[] { "currency_mismatch", "invalid_amount" }));
            Assert.That(await TransactionsAsync(), Is.Empty);
            Assert.That(await ImportsAsync(), Is.Empty);
        });
    }

    [Test]
    public async Task Import_AddsPendingTransactions_PostedTogetherOnceAccountsAnswers()
    {
        var response = await ImportAsync(TwoShops());
        var import = await ReadAsync(response);
        var pending = await TransactionsAsync();
        await ConfirmLastStepAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(response.Headers.Location?.ToString(), Is.EqualTo($"/transactions/imports/{import.GetProperty("id").GetGuid()}"));
            Assert.That(import.GetProperty("status").GetString(), Is.EqualTo("pending"));
            Assert.That(import.GetProperty("transactionCount").GetInt32(), Is.EqualTo(2));
            Assert.That(_factory.Bus.OfType<StartStatementPosting>().Single().Items, Has.Count.EqualTo(2));
            Assert.That(pending.Select(x => x.GetProperty("status").GetString()), Is.All.EqualTo("pending"));
            Assert.That(pending.Select(x => x.GetProperty("source").GetString()), Is.All.EqualTo("statement"));
            Assert.That((await TransactionsAsync()).Select(x => x.GetProperty("status").GetString()), Is.All.EqualTo("posted"));
            Assert.That((await ImportsAsync()).Single().GetProperty("status").GetString(), Is.EqualTo("posted"));
        });
    }

    [Test]
    public async Task TheSameFileAgain_HasNothingToImport()
    {
        await ImportAsync(TwoShops());

        var preview = await ReadAsync(await PreviewAsync(TwoShops()));
        var again = await ImportAsync(TwoShops(), includedLines: [.. preview.GetProperty("lines").EnumerateArray().Select(x => x.GetProperty("lineNumber").GetInt32())]);

        Assert.Multiple(async () =>
        {
            Assert.That(MatchesOf(preview), Is.All.EqualTo("duplicate"));
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That((await ReadAsync(again)).GetProperty("reason").GetString(), Is.EqualTo("nothing_to_import"));
        });
    }

    [Test]
    public async Task APossibleDuplicate_IsImportedOnlyWhenTheUserSaysSo()
    {
        await RecordAsync(-25m, "2026-11-20");
        var file = new IngStatementFile()
            .Row("2026-11-20", "-25,00", "Biedronka", reference: "A")
            .Row("2026-11-20", "-25,00", "Biedronka", reference: "B");

        var preview = await ReadAsync(await PreviewAsync(file));
        var without = await ReadAsync(await ImportAsync(file));
        var with = await ReadAsync(await ImportAsync(file, includedLines: [file.FirstRow]));

        Assert.Multiple(() =>
        {
            Assert.That(MatchesOf(preview), Is.EqualTo(new[] { "possible_duplicate", "new" }));
            Assert.That(without.GetProperty("transactionCount").GetInt32(), Is.EqualTo(1));
            Assert.That(with.GetProperty("transactionCount").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ADeclinedImport_LeavesNoTransactions_AndCanBeRepeated()
    {
        var import = await ReadAsync(await ImportAsync(TwoShops()));
        var step = _factory.Bus.OfType<StartStatementPosting>().Last();
        await SendAsync(new DeclineStatementPostingCommand(step.ImportId, step.StepId, DeclineReason.CurrencyMismatch));

        var declined = await _client.GetFromJsonAsync<JsonElement>($"/transactions/imports/{import.GetProperty("id").GetGuid()}");

        Assert.Multiple(async () =>
        {
            Assert.That(declined.GetProperty("status").GetString(), Is.EqualTo("rejected"));
            Assert.That(declined.GetProperty("declineReason").GetString(), Is.EqualTo("currency_mismatch"));
            Assert.That(await TransactionsAsync(), Is.Empty);
            Assert.That((await ImportAsync(TwoShops())).StatusCode, Is.EqualTo(HttpStatusCode.Created));
        });
    }

    [Test]
    public async Task Revert_TakesTheWholeImportOff_OnceItIsPosted()
    {
        var id = (await ReadAsync(await ImportAsync(TwoShops()))).GetProperty("id").GetGuid();
        var tooEarly = await _client.PostAsync($"/transactions/imports/{id}/revert", null);
        await ConfirmLastStepAsync();

        var response = await _client.PostAsync($"/transactions/imports/{id}/revert", null);
        var step = _factory.Bus.OfType<StartStatementPosting>().Last().Step;
        await ConfirmLastStepAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(tooEarly.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(step, Is.EqualTo(PostingStep.Delete));
            Assert.That(await TransactionsAsync(), Is.Empty);
            Assert.That(await ImportsAsync(), Is.Empty);
        });
    }

    [Test]
    public async Task AnImportedTransaction_TakesOnlyACategoryAndANote()
    {
        await ImportAsync(TwoShops());
        await ConfirmLastStepAsync();
        var id = (await TransactionsAsync())[0].GetProperty("id").GetGuid();

        var change = await _client.PutAsJsonAsync($"/transactions/{id}", new { amount = -1m, bookedOn = "2026-11-20", description = "Other" });
        var deletion = await _client.DeleteAsync($"/transactions/{id}");
        var category = await _client.PutAsJsonAsync($"/transactions/{id}/category", new { category = "health", applyToCounterparty = false });
        var note = await _client.PutAsJsonAsync($"/transactions/{id}/note", new { note = "For the trip" });
        var transaction = await _client.GetFromJsonAsync<JsonElement>($"/transactions/{id}");

        Assert.Multiple(() =>
        {
            Assert.That(change.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(deletion.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(category.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(note.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(transaction.GetProperty("category").GetString(), Is.EqualTo("health"));
            Assert.That(transaction.GetProperty("note").GetString(), Is.EqualTo("For the trip"));
        });
    }

    [TestCase("Jan Testowy", "entertainment")]
    [TestCase("Another shop", "other")]
    public async Task ACategoryDecision_FollowsTheAccountNumber_UnlessSeveralCounterpartiesShareIt(string secondName, string expected)
    {
        await ImportAsync(new IngStatementFile()
            .Row("2026-11-20", "-10,00", "Jan Testowy", reference: "A", account: OwnAccount)
            .Row("2026-11-20", "-11,00", secondName, reference: "B", account: OwnAccount));
        var transaction = (await TransactionsAsync()).Single(x => x.GetProperty("amount").GetDecimal() == -10m);
        await _client.PutAsJsonAsync(
            $"/transactions/{transaction.GetProperty("id").GetGuid()}/category", new { category = "entertainment", applyToCounterparty = true });

        var preview = await ReadAsync(await PreviewAsync(
            new IngStatementFile().Row("2026-11-25", "-12,00", "Testowy J.", reference: "C", account: OwnAccount)));

        Assert.That(preview.GetProperty("lines")[0].GetProperty("category").GetString(), Is.EqualTo(expected));
    }

    [Test]
    public async Task AnUnusableFile_SaysWhy()
    {
        var several = TwoShops();
        several.Accounts.Add(IngStatementFile.FirstAccount);
        var tooLarge = new byte[StatementPlanner.MaxFileBytes + 1];

        Assert.Multiple(async () =>
        {
            Assert.That(await ReasonAsync(await PostAsync(_client, "/preview", Encoding.UTF8.GetBytes("a;b"))), Is.EqualTo("unknown_format"));
            Assert.That(await ReasonAsync(await PreviewAsync(several)), Is.EqualTo("several_accounts"));
            Assert.That(await ReasonAsync(await PostAsync(_client, "/preview", tooLarge)), Is.EqualTo("too_large"));
        });
    }

    [Test]
    public async Task AnotherUsersAccountAndImport_AreNotFound()
    {
        var id = (await ReadAsync(await ImportAsync(TwoShops()))).GetProperty("id").GetGuid();
        using var otherUser = _factory.ClientFor(OtherUserId);

        Assert.Multiple(async () =>
        {
            Assert.That((await PostAsync(otherUser, "", TwoShops().ToBytes())).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That((await PostAsync(otherUser, "/preview", TwoShops().ToBytes())).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That((await otherUser.GetAsync($"/transactions/imports/{id}")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That((await otherUser.PostAsync($"/transactions/imports/{id}/revert", null)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task AClosedAccount_TakesNoImport()
    {
        await SendAsync(new TrackAccountClosedCommand(AccountId, UserId, 2));

        Assert.That((await ImportAsync(TwoShops())).StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    private static IngStatementFile TwoShops()
        => new IngStatementFile()
            .Row("2026-11-20", "-25,00", "Biedronka", reference: "A")
            .Row("2026-11-19", "-5,00", "Hotel", reference: "B");

    private static IEnumerable<string?> MatchesOf(JsonElement preview)
        => preview.GetProperty("lines").EnumerateArray().Select(x => x.GetProperty("match").GetString());

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string?> ReasonAsync(HttpResponseMessage response)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        return (await ReadAsync(response)).GetProperty("reason").GetString();
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, byte[] file, params int[] includedLines)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(AccountId.ToString()), "accountId" },
            { new ByteArrayContent(file), "file", "statement.csv" }
        };
        foreach (var line in includedLines)
        {
            form.Add(new StringContent(line.ToString(CultureInfo.InvariantCulture)), "includedLines");
        }

        return await client.PostAsync($"/transactions/imports{path}", form);
    }

    private Task<HttpResponseMessage> PreviewAsync(IngStatementFile file) => PostAsync(_client, "/preview", file.ToBytes());

    private Task<HttpResponseMessage> ImportAsync(IngStatementFile file, params int[] includedLines)
        => PostAsync(_client, "", file.ToBytes(), includedLines);

    private async Task<List<JsonElement>> TransactionsAsync()
        => [.. (await _client.GetFromJsonAsync<JsonElement>("/transactions")).GetProperty("items").EnumerateArray()];

    private async Task<List<JsonElement>> ImportsAsync()
        => [.. (await _client.GetFromJsonAsync<JsonElement>($"/transactions/imports?accountId={AccountId}")).EnumerateArray()];

    private async Task RecordAsync(decimal amount, string bookedOn)
        => (await _client.PostAsJsonAsync("/transactions", new { accountId = AccountId, amount, bookedOn, description = "Shop" }))
            .EnsureSuccessStatusCode();

    private Task ConfirmLastStepAsync()
    {
        var step = _factory.Bus.OfType<StartStatementPosting>().Last();
        return SendAsync(new ConfirmStatementPostingCommand(step.ImportId, step.StepId));
    }

    private async Task SendAsync(IBaseRequest command)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send((object)command);
    }
}
