using NUnit.Framework;

using Vaultly.Core.Amounts;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.Categories;
using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.Tests;

[TestFixture]
public sealed class CategoryTests
{
    [TestCase("ŻABKA Z1234 K.2", "zabka k")]
    [TestCase("  McDonald's 77, Łódź ", "mcdonald s lodz")]
    [TestCase("12345 678", "12345 678")]
    [TestCase("***", "***")]
    public void Counterparty_IsTheSimplifiedDescription(string description, string expected)
        => Assert.That(CounterpartyOf(description).Value, Is.EqualTo(expected));

    [TestCase("BIEDRONKA 4521 WARSZAWA", -50, TransactionCategory.Groceries)]
    [TestCase("Żabka Z9876", -8, TransactionCategory.Groceries)]
    [TestCase("UBER *TRIP", -20, TransactionCategory.Transport)]
    [TestCase("UBER *EATS", -40, TransactionCategory.Restaurants)]
    [TestCase("Amazon Prime", -49, TransactionCategory.Subscriptions)]
    [TestCase("Wynagrodzenie 11/2026", 9000, TransactionCategory.Salary)]
    [TestCase("Wynagrodzenie dla opiekunki", -900, TransactionCategory.Other)]
    [TestCase("Przelew na telefon 500 600 700", -40, TransactionCategory.PersonalTransfer)]
    [TestCase("Smart Saver", -2, TransactionCategory.SavingsAndInvestments)]
    [TestCase("Dinozaur", -30, TransactionCategory.Other)]
    [TestCase("Jan Testowy", -30, TransactionCategory.Other)]
    public void BuiltInRules_RecognizeWholeWords_AndPreferTheLongestPhrase(string description, decimal amount, TransactionCategory expected)
        => Assert.That(BuiltInCategoryRules.Match(new TransactionDescription(description), null, amount), Is.EqualTo(expected));

    [Test]
    public void BuiltInPhrases_AreSpelledLikeCounterparties_AndBelongToOneCategory()
    {
        var phrases = BuiltInCategoryRules.Phrases.Values.SelectMany(x => x).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(phrases.Where(phrase => CounterpartyOf(phrase).Value != phrase), Is.Empty);
            Assert.That(phrases, Is.Unique);
        });
    }

    [Test]
    public void ChosenCategory_IsNotReplacedByTheRules_UntilReset()
    {
        var transaction = Recorded();

        transaction.ChooseCategory(TransactionCategory.Health);
        transaction.Categorize(TransactionCategory.Groceries);
        var chosen = (transaction.Category, transaction.CategorySource);
        transaction.ResetCategory(TransactionCategory.Groceries);

        Assert.Multiple(() =>
        {
            Assert.That(chosen, Is.EqualTo((TransactionCategory.Health, CategorySource.Manual)));
            Assert.That(transaction.Category, Is.EqualTo(TransactionCategory.Groceries));
            Assert.That(transaction.CategorySource, Is.EqualTo(CategorySource.Automatic));
        });
    }

    [Test]
    public void Category_ChangesWhilePending_WithoutAnotherStep()
    {
        var transaction = Recorded();
        var step = transaction.PendingStepId;

        transaction.ChooseCategory(TransactionCategory.Health);

        Assert.Multiple(() =>
        {
            Assert.That(transaction.PendingStepId, Is.EqualTo(step));
            Assert.That(transaction.DomainEvents, Has.Count.EqualTo(1));
        });
    }

    private static Counterparty CounterpartyOf(string description) => Counterparty.Of(new TransactionDescription(description));

    private static Transaction Recorded()
        => Transaction.Record(
            Account.Opened(new AccountId(Guid.NewGuid()), new OwnerId(Guid.NewGuid()), new Currency("PLN"), 1),
            -50m,
            new DateOnly(2026, 11, 20),
            new TransactionDescription("Biedronka"),
            null,
            DateTimeOffset.UnixEpoch);
}
