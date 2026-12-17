namespace Vaultly.Transactions.Domain.Categories;

public enum TransactionCategory
{
    Groceries,
    Restaurants,
    Transport,
    Shopping,
    Housing,
    Bills,
    Subscriptions,
    Insurance,
    Health,
    Entertainment,
    Travel,
    Education,
    Salary,
    OtherIncome,

    /// <summary>Money moved between the user's own accounts: neither spent nor earned.</summary>
    OwnTransfer,

    /// <summary>Money sent to or received from people, e.g. friends.</summary>
    PersonalTransfer,
    SavingsAndInvestments,
    CashWithdrawal,
    BankFees,

    /// <summary>No rule recognized the transaction.</summary>
    Other
}
