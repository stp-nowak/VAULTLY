using AccountsDeclineReason = Vaultly.Accounts.PublicTypes.Commands.DeclineReason;
using DeclineReason = Vaultly.Transactions.Domain.Transactions.DeclineReason;

namespace Vaultly.Transactions.Infrastructure.Postings;

internal static class AccountsDeclineReasons
{
    public static DeclineReason ToDomain(this AccountsDeclineReason reason) => reason switch
    {
        AccountsDeclineReason.AccountNotFound => DeclineReason.AccountNotFound,
        AccountsDeclineReason.AccountClosed => DeclineReason.AccountClosed,
        AccountsDeclineReason.CurrencyMismatch => DeclineReason.CurrencyMismatch,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null)
    };
}
