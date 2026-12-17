using Vaultly.Core;

namespace Vaultly.Transactions.Domain.Transactions.Exceptions;

public sealed class ImportedTransactionException(TransactionId transactionId)
    : DomainException($"Transaction {transactionId} was imported; only its category and note can be changed.");
