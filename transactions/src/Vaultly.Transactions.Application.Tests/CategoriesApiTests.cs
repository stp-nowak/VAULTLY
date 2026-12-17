using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using MediatR;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using Vaultly.Transactions.Application.Features.Accounts.TrackAccountOpened;
using Vaultly.Transactions.Application.Features.Categories.CategorizeExisting;

namespace Vaultly.Transactions.Application.Tests;

[TestFixture]
public sealed class CategoriesApiTests
{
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

    [TestCase("Biedronka 12", null, "groceries", "automatic")]
    [TestCase("Unknown shop", null, "other", "automatic")]
    [TestCase("Biedronka 12", "health", "health", "manual")]
    public async Task Record_HasTheChosenCategory_OrTheOneTheRulesFind(string description, string? chosen, string category, string source)
        => Assert.That(await CategoryOfAsync(await RecordAsync(description, chosen)), Is.EqualTo((category, source)));

    [Test]
    public async Task ChangingTheCategory_OfOneTransaction_LeavesTheOthers()
    {
        var changed = await RecordAsync("Corner shop 1");
        var other = await RecordAsync("Corner shop 2");

        var response = await ChangeCategoryAsync(_client, changed, "groceries", applyToCounterparty: false);

        Assert.Multiple(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(await CategoryOfAsync(changed), Is.EqualTo(("groceries", "manual")));
            Assert.That(await CategoryOfAsync(other), Is.EqualTo(("other", "automatic")));
        });
    }

    [Test]
    public async Task ApplyingToTheCounterparty_ReachesPastAndFutureTransactions_ButNotTheUsersOtherChoices()
    {
        var changed = await RecordAsync("Corner shop 1");
        var past = await RecordAsync("CORNER SHOP 2");
        var chosen = await RecordAsync("Corner shop 3", "health");

        await ChangeCategoryAsync(_client, changed, "shopping", applyToCounterparty: true);
        await ChangeCategoryAsync(_client, changed, "groceries", applyToCounterparty: true);
        var future = await RecordAsync("Corner shop 4");

        Assert.Multiple(async () =>
        {
            Assert.That(await CategoryOfAsync(past), Is.EqualTo(("groceries", "automatic")));
            Assert.That(await CategoryOfAsync(future), Is.EqualTo(("groceries", "automatic")));
            Assert.That(await CategoryOfAsync(chosen), Is.EqualTo(("health", "manual")));
        });
    }

    [Test]
    public async Task ChangingTheCategory_OfAnotherUsersTransaction_IsNotFound()
    {
        var id = await RecordAsync("Corner shop");
        using var otherUser = _factory.ClientFor(OtherUserId);

        Assert.That((await ChangeCategoryAsync(otherUser, id, "health", true)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task ChangingTheCategory_WithoutOne_OrToAnUnknownOne_IsABadRequest()
    {
        var id = await RecordAsync("Corner shop");

        Assert.Multiple(async () =>
        {
            Assert.That((await _client.PutAsJsonAsync($"/transactions/{id}/category", new { applyToCounterparty = false })).StatusCode,
                Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That((await ChangeCategoryAsync(_client, id, "nonsense", false)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }

    [Test]
    public async Task List_FiltersByCategory()
    {
        var groceries = await RecordAsync("Biedronka");
        await RecordAsync("Netflix");

        var page = await _client.GetFromJsonAsync<JsonElement>("/transactions?category=groceries");

        Assert.Multiple(async () =>
        {
            Assert.That(page.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()), Is.EqualTo(new[] { groceries }));
            Assert.That((await _client.GetAsync("/transactions?category=nonsense")).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }

    [Test]
    public async Task TransactionsRecordedBeforeCategories_GetOne_AndOnlyOnce()
    {
        var id = await RecordAsync("Biedronka");
        await _factory.WithDatabaseAsync(async dbContext =>
        {
            var entry = dbContext.Entry(await dbContext.Transactions.SingleAsync());
            entry.Property(x => x.Counterparty).CurrentValue = null;
            entry.Property(x => x.Category).CurrentValue = Domain.Categories.TransactionCategory.Other;
        });

        var first = await CategorizeExistingAsync();
        var second = await CategorizeExistingAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(first, Is.EqualTo(1));
            Assert.That(second, Is.Zero);
            Assert.That(await CategoryOfAsync(id), Is.EqualTo(("groceries", "automatic")));
        });
    }

    private static Task<HttpResponseMessage> ChangeCategoryAsync(HttpClient client, Guid id, string category, bool applyToCounterparty)
        => client.PutAsJsonAsync($"/transactions/{id}/category", new { category, applyToCounterparty });

    private async Task<Guid> RecordAsync(string description, string? category = null)
    {
        var response = await _client.PostAsJsonAsync("/transactions",
            new { accountId = AccountId, amount = -10m, bookedOn = "2026-11-20", description, category });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<(string? Category, string? Source)> CategoryOfAsync(Guid id)
    {
        var transaction = await _client.GetFromJsonAsync<JsonElement>($"/transactions/{id}");
        return (transaction.GetProperty("category").GetString(), transaction.GetProperty("categorySource").GetString());
    }

    private async Task<int> CategorizeExistingAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CategorizeExistingCommand(10));
    }

    private async Task SendAsync(IBaseRequest command)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(command);
    }
}
