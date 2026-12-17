using MediatR;

using Microsoft.EntityFrameworkCore;

using Moq;

using NUnit.Framework;

using Rebus.TestHelpers;
using Rebus.TestHelpers.Events;

using Vaultly.Accounts.Application.Features.Accounts.GetBalanceHistory;
using Vaultly.Accounts.Application.Features.Postings.PostStatement;
using Vaultly.Accounts.Domain.Accounts;
using Vaultly.Accounts.Infrastructure.Accounts;
using Vaultly.Accounts.Infrastructure.Persistence;
using Vaultly.Accounts.Infrastructure.Postings;
using Vaultly.Accounts.PublicTypes.Commands;
using Vaultly.Core;
using Vaultly.Core.Amounts;

namespace Vaultly.Accounts.Application.Tests;

[TestFixture]
public sealed class StatementPostingTests
{
    private static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateOnly OpeningDay = new(2026, 11, 20);

    private static readonly StatementItem[] Items =
    [
        new(Guid.NewGuid(), 300m, OpeningDay.AddDays(-10)),
        new(Guid.NewGuid(), -50m, OpeningDay),
        new(Guid.NewGuid(), -20m, OpeningDay.AddDays(1))
    ];

    private AccountsDbContext _dbContext = null!;
    private Account _account = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new AccountsDbContext(new DbContextOptionsBuilder<AccountsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);
        _account = Account.Open(new OwnerId(Owner), new AccountName("Everyday"), AccountType.Checking,
            new Money(1000m, new Currency("PLN")), new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero));
        _dbContext.Accounts.Add(_account);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task Record_MovesTheBalanceOnlyByWhatWasBookedAfterTheOpening_AndEarlierItemsExtendTheHistory()
    {
        var declined = await PostAsync(StatementPostingOperation.Record);

        var history = await new GetBalanceHistoryHandler(new BalanceHistoryReadService(_dbContext))
            .Handle(new GetBalanceHistoryQuery(Owner, _account.Id.Value, null, null), CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(declined, Is.Null);
            Assert.That(_account.Balance, Is.EqualTo(980m));
            Assert.That(_account.OpeningBalance, Is.EqualTo(750m));
            Assert.That(history.Select(day => day.Balance), Is.EqualTo(new[] { 1050m, 1000m, 980m }));
        });
    }

    [Test]
    public async Task Revert_BringsTheAccountBackToWhereItWas()
    {
        await PostAsync(StatementPostingOperation.Record);

        await PostAsync(StatementPostingOperation.Revert);

        Assert.Multiple(() =>
        {
            Assert.That(_account.Balance, Is.EqualTo(1000m));
            Assert.That(_account.OpeningBalance, Is.EqualTo(1000m));
            Assert.That(_dbContext.Postings.Count(posting => !posting.IsDeleted), Is.Zero);
        });
    }

    [Test]
    public async Task TheSameStepAgain_ChangesNothing()
    {
        var step = Guid.NewGuid();
        await PostAsync(StatementPostingOperation.Record, step);

        var declined = await PostAsync(StatementPostingOperation.Record, step);

        Assert.Multiple(() =>
        {
            Assert.That(declined, Is.Null);
            Assert.That(_account.Balance, Is.EqualTo(980m));
        });
    }

    [Test]
    public async Task AForeignAccount_AnotherCurrency_OrAClosedAccount_DeclineTheWholeStatement()
    {
        var foreign = await PostAsync(StatementPostingOperation.Record, owner: Guid.NewGuid());
        var currency = await PostAsync(StatementPostingOperation.Record, currency: "EUR");
        _account.Close(DateTimeOffset.UnixEpoch);
        var closed = await PostAsync(StatementPostingOperation.Record);

        Assert.Multiple(() =>
        {
            Assert.That(foreign, Is.EqualTo(DeclineReason.AccountNotFound));
            Assert.That(currency, Is.EqualTo(DeclineReason.CurrencyMismatch));
            Assert.That(closed, Is.EqualTo(DeclineReason.AccountClosed));
            Assert.That(_dbContext.Postings.Count(), Is.Zero);
        });
    }

    [Test]
    public async Task MessageHandler_RepliesPosted_OrDeclinedWithTheReason()
    {
        var sender = new Mock<ISender>();
        sender.SetupSequence(x => x.Send(It.IsAny<PostStatementCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DeclineReason?)null)
            .ReturnsAsync(DeclineReason.AccountClosed);
        var bus = new FakeBus();
        var (step, import) = (Guid.NewGuid(), Guid.NewGuid());
        var message = new PostStatement(step, import, _account.Id.Value, Owner, StatementPostingOperation.Record, "PLN", Items);

        await new PostStatementMessageHandler(sender.Object, bus).Handle(message);
        await new PostStatementMessageHandler(sender.Object, bus).Handle(message);

        Assert.That(bus.Events.OfType<ReplyMessageSent>().Select(x => x.ReplyMessage), Is.EqualTo(new object[]
        {
            new StatementPosted(step, import),
            new StatementDeclined(step, import, DeclineReason.AccountClosed)
        }));
    }

    private async Task<DeclineReason?> PostAsync(
        StatementPostingOperation operation, Guid? step = null, Guid? owner = null, string currency = "PLN")
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken cancellationToken) => _dbContext.SaveChangesAsync(cancellationToken));
        return await new PostStatementHandler(new AccountRepository(_dbContext), new PostingRepository(_dbContext), unitOfWork.Object)
            .Handle(
                new PostStatementCommand(step ?? Guid.NewGuid(), _account.Id.Value, owner ?? Owner, operation, currency, Items),
                CancellationToken.None);
    }
}
