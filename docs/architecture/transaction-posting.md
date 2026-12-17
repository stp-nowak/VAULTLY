# Transaction posting

How a transaction a user enters in Transactions, or imports from a bank statement, reaches the balance owned by Accounts, and what happens when Accounts
refuses it. Services own their databases, so the two never share a transaction; they agree through messages over
RabbitMQ (Rebus, [`core/AGENTS.md`](../../core/AGENTS.md#messaging-between-services)).

**In one sentence:** every change of a transaction that moves money is a *step* that the Transactions service's
posting saga sends to Accounts as `PostTransaction`; Accounts applies it or declines it, and Transactions confirms the
step or undoes it (compensation).

## Participants
| Who | Owns |
|---|---|
| Transactions (`transactions/`) | Transactions and their status; a copy of each account (owner, currency, closed) |
| `TransactionPostingSaga` (in Transactions) | One running step: what to send, how many times it was sent |
| `StatementPostingSaga` (in Transactions) | The same for one step of a whole statement import |
| Accounts (`accounts/`) | Accounts, balances, one `Posting` per transaction (what it adds to the balance) |

## Recording a transaction
```mermaid
sequenceDiagram
    actor U as User
    participant T as Transactions API
    participant TDB as Transactions DB
    participant S as Posting saga
    participant A as Accounts
    participant ADB as Accounts DB

    U->>T: POST /transactions
    T->>T: copy of the account: user's, open, currency
    T->>TDB: transaction (pending, step id) + StartPosting in the outbox — one commit
    T-->>U: 201 status: pending
    TDB-->>S: StartPosting (outbox → own queue)
    S->>A: PostTransaction(step id, amount, currency, day)
    S->>S: defer PostingTimedOut (1 min)
    alt account found, open, same currency
        A->>ADB: Posting + balance — one commit
        A-->>S: TransactionPosted
        S->>T: ConfirmPosting → posted
    else
        A-->>S: TransactionDeclined(reason)
        S->>T: DeclinePosting → rejected(reason)
    end
```

Changing the amount or day and deleting run the same way, with `Change` and `Delete` steps.

## Compensation
Accounts may decline a step Transactions already accepted. Its copy of the account can lag: the user closed the account
a moment before, and `AccountClosed` has not arrived yet. The step is then undone in Transactions:

| Step | Declined → |
|---|---|
| Record | `rejected` with the reason; never touched the balance; can only be deleted |
| Change (amount or day) | back to the posted amount and day, `posted`, with the reason |
| Delete | back to `posted`, with the reason |

A transaction is `pending` while a step runs and takes no other step (409), so steps of one transaction never overlap.

## Statement imports
A bank statement brings up to 5000 transactions at once. They are one step with one message, not one saga each, so
the balance changes once and the import never ends up half applied.

```mermaid
sequenceDiagram
    actor U as User
    participant T as Transactions API
    participant S as Statement saga
    participant A as Accounts

    U->>T: POST /transactions/imports (file)
    T->>T: import + its transactions (pending, common step id) + StartStatementPosting — one commit
    T-->>U: 201 status: pending
    T-->>S: StartStatementPosting (outbox → own queue)
    S->>A: PostStatement(step id, Record, all items)
    alt account found, open, same currency
        A->>A: one Posting per transaction + balance — one commit
        A-->>S: StatementPosted
        S->>T: ConfirmStatementPosting → import and transactions posted
    else
        A-->>S: StatementDeclined(reason)
        S->>T: DeclineStatementPosting → import rejected, its transactions deleted
    end
```

- **Days up to the account's opening only extend its history.** The opening balance the user entered already contains
  them, so Accounts moves the starting point of the history back and leaves the current balance as it is. Later
  transactions change the balance.
- **Reverting** an import is a step too (`Revert`): Accounts takes all its transactions off, then they are deleted. A
  declined revert puts the import back to `posted`. An imported transaction has no steps of its own.
- **Imported once.** A unique index on the account and the bank's transaction number stops the same transaction from
  being stored twice, also when two imports run at the same time (409).

## Delivery guarantees
- **Nothing lost on the way.** `StartPosting` is written to the outbox in the same commit as the pending transaction.
  Rebus forwards it after the commit, also after a crash or while RabbitMQ is down. Queues are durable, so a stopped
  Accounts gets its messages when it starts.
- **At least once, applied once.** A message can arrive twice, for example a redelivery after a crash before the
  acknowledgement. Accounts keeps the last applied step id per posting and only repeats the answer. Transactions
  ignores an answer to a step that is no longer pending. The saga ignores a second `StartPosting`. The account copy
  ignores events older than its version.
- **No answer.** The saga sends `PostTransaction` again every minute, up to 5 times, then logs an error and leaves the
  transaction pending. A message that fails 5 times in a row lands in `<service>.error` (RabbitMQ UI,
  http://localhost:15672).
