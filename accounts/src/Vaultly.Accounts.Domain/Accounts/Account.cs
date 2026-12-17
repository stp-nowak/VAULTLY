using Vaultly.Accounts.Domain.Accounts.Events;
using Vaultly.Core;
using Vaultly.Core.Amounts;

namespace Vaultly.Accounts.Domain.Accounts;

/// <summary>
/// A financial account of one user in one currency. Its balance starts at the opening balance; later it changes
/// only through the user's transactions. A closed account cannot be changed.
/// </summary>
public sealed class Account : AggregateRoot
{
    private Account()
    {
    }

    public AccountId Id { get; private set; }

    public OwnerId OwnerId { get; private set; }

    public AccountName Name { get; private set; } = null!;

    public AccountType Type { get; private set; }

    public Currency Currency { get; private set; } = null!;

    /// <summary>The balance before the oldest transaction of the account's history.</summary>
    public decimal OpeningBalance { get; private set; }

    public decimal Balance { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public bool IsClosed => ClosedAt is not null;

    /// <summary>Counts the changes of the account, starting at 1 when it is opened.</summary>
    public int Version { get; private set; }

    public static Account Open(OwnerId ownerId, AccountName name, AccountType type, Money openingBalance, DateTimeOffset now)
    {
        if (!Enum.IsDefined(type))
        {
            throw new InvalidValueException("Unknown account type.");
        }

        var account = new Account
        {
            Id = AccountId.New(),
            OwnerId = ownerId,
            Name = name,
            Type = type,
            Currency = openingBalance.Currency,
            OpeningBalance = openingBalance.Amount,
            Balance = openingBalance.Amount,
            OpenedAt = now,
            Version = 1
        };

        account.RaiseDomainEvent(new AccountOpened(account.Id, ownerId, type, account.Currency, account.Version));
        return account;
    }

    public void Rename(AccountName name)
    {
        EnsureOpen();
        Name = name;
        Version++;
    }

    public void Close(DateTimeOffset now)
    {
        EnsureOpen();
        ClosedAt = now;
        Version++;
        RaiseDomainEvent(new AccountClosed(Id, OwnerId, Version));
    }

    /// <summary>
    /// Replaces what one transaction adds to the balance: <paramref name="previousEffect"/> is what it added so far,
    /// <paramref name="newEffect"/> what it adds from now on (0 once deleted).
    /// </summary>
    public void ApplyPosting(decimal previousEffect, decimal newEffect)
    {
        EnsureOpen();
        Balance += newEffect - previousEffect;
        Version++;
    }

    /// <summary>
    /// Whether the opening balance already includes what was booked on <paramref name="day"/>: every day up to and
    /// including the one the account was opened on.
    /// </summary>
    public bool IsBeforeOpening(DateOnly day) => day <= DateOnly.FromDateTime(OpenedAt.UtcDateTime);

    /// <summary>
    /// Like <see cref="ApplyPosting"/> for a transaction from before the account was opened: the balance stays, the
    /// opening balance moves to what it was before that transaction.
    /// </summary>
    public void ExtendHistory(decimal previousEffect, decimal newEffect)
    {
        EnsureOpen();
        OpeningBalance -= newEffect - previousEffect;
        Version++;
    }

    private void EnsureOpen()
    {
        if (IsClosed)
        {
            throw new AccountClosedException(Id);
        }
    }
}
