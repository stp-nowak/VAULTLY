using MediatR;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using NUnit.Framework;

using Rebus.TestHelpers;
using Rebus.TestHelpers.Events;

using Vaultly.Accounts.PublicTypes.Commands;
using Vaultly.Transactions.Application.Features.Postings;
using Vaultly.Transactions.Application.Features.Postings.ConfirmStatementPosting;
using Vaultly.Transactions.Application.Features.Postings.DeclineStatementPosting;
using Vaultly.Transactions.Domain.Transactions;
using Vaultly.Transactions.Infrastructure.Postings;

using AccountsDeclineReason = Vaultly.Accounts.PublicTypes.Commands.DeclineReason;
using DeclineReason = Vaultly.Transactions.Domain.Transactions.DeclineReason;

namespace Vaultly.Transactions.Application.Tests;

[TestFixture]
public sealed class StatementPostingSagaTests
{
    private static readonly Guid Step = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid Import = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid Transaction = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Account = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateOnly Day = new(2026, 11, 20);

    private FakeBus _bus = null!;
    private Mock<ISender> _sender = null!;
    private SagaFixture<StatementPostingSaga> _saga = null!;

    [SetUp]
    public void SetUp()
    {
        _bus = new FakeBus();
        _sender = new Mock<ISender>();
        _saga = SagaFixture.For(() => new StatementPostingSaga(_bus, _sender.Object, NullLogger<StatementPostingSaga>.Instance));
    }

    [TearDown]
    public void TearDown() => _saga.Dispose();

    [TestCase(PostingStep.Record, StatementPostingOperation.Record)]
    [TestCase(PostingStep.Delete, StatementPostingOperation.Revert)]
    public void Start_SendsAllTransactionsToAccounts_InOneMessage(PostingStep step, StatementPostingOperation operation)
    {
        Start(step);

        var sent = SentToAccounts().Single();
        Assert.Multiple(() =>
        {
            Assert.That(sent with { Items = [] }, Is.EqualTo(new PostStatement(Step, Import, Account, Owner, operation, "PLN", [])));
            Assert.That(sent.Items, Is.EqualTo(new[] { new StatementItem(Transaction, -50m, Day) }));
            Assert.That(_bus.Events.OfType<MessageDeferredToSelf>().Select(x => x.CommandMessage),
                Is.EqualTo(new object[] { new StatementPostingTimedOut(Step) }));
        });
    }

    [Test]
    public void Posted_ConfirmsTheStep_AndEndsTheSaga()
    {
        Start();

        _saga.Deliver(new StatementPosted(Step, Import));

        _sender.Verify(x => x.Send(new ConfirmStatementPostingCommand(Import, Step), It.IsAny<CancellationToken>()), Times.Once);
        Assert.That(_saga.Data, Is.Empty);
    }

    [Test]
    public void Declined_UndoesTheStep_WithTheReason_AndEndsTheSaga()
    {
        Start();

        _saga.Deliver(new StatementDeclined(Step, Import, AccountsDeclineReason.AccountClosed));

        _sender.Verify(
            x => x.Send(new DeclineStatementPostingCommand(Import, Step, DeclineReason.AccountClosed), It.IsAny<CancellationToken>()),
            Times.Once);
        Assert.That(_saga.Data, Is.Empty);
    }

    [Test]
    public void WithoutAnAnswer_TheWholeStepIsSentAgain_UpToTheLimit()
    {
        Start();
        Start();

        for (var i = 0; i < TransactionPostingSaga.MaxAttempts + 2; i++)
        {
            _saga.Deliver(new StatementPostingTimedOut(Step));
        }

        Assert.Multiple(() =>
        {
            Assert.That(SentToAccounts(), Has.Count.EqualTo(TransactionPostingSaga.MaxAttempts));
            Assert.That(SentToAccounts().Select(x => x.Items.Count), Is.All.EqualTo(1));
            Assert.That(_saga.Data, Is.Not.Empty);
        });
    }

    private void Start(PostingStep step = PostingStep.Record)
        => _saga.Deliver(new StartStatementPosting(
            Step, Import, Account, Owner, step, "PLN", [new StartStatementPostingItem(Transaction, -50m, Day)]));

    private List<PostStatement> SentToAccounts() => [.. _bus.Events.OfType<MessageSent>().Select(x => x.CommandMessage).OfType<PostStatement>()];
}
