using System.Data.Common;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Vaultly.Core;
using Vaultly.Transactions.Application.Features.StatementImports;
using Vaultly.Transactions.Application.Features.Transactions;
using Vaultly.Transactions.Application.Features.Transactions.GetTransactions;
using Vaultly.Transactions.Application.Features.Transactions.RecordTransaction;
using Vaultly.Transactions.Domain.Accounts;
using Vaultly.Transactions.Domain.StatementImports;
using Vaultly.Transactions.Domain.Transactions.Exceptions;

namespace Vaultly.Transactions.Api.Http;

/// <summary>
/// Answers rule violations as problem details: an unknown or foreign transaction, import or account is 404; a closed
/// account, a pending, rejected or imported transaction, an import that is not posted and a concurrent change are 409;
/// any other domain rule, an invalid page request (cursor, limit) and an unusable statement (its <c>reason</c> for the
/// client) are 400. Everything else stays a 500.
/// </summary>
internal sealed class TransactionsProblems(IProblemDetailsService problemDetails) : IExceptionHandler
{
    private const string UniqueViolation = "23505";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? status = exception switch
        {
            TransactionNotFoundException or AccountNotFoundException or StatementImportNotFoundException
                => StatusCodes.Status404NotFound,
            AccountClosedException or TransactionPendingException or TransactionRejectedException
                or ImportedTransactionException or StatementImportNotPostedException or DbUpdateConcurrencyException
                or DbUpdateException { InnerException: DbException { SqlState: UniqueViolation } } => StatusCodes.Status409Conflict,
            DomainException or InvalidPageRequestException or InvalidStatementException => StatusCodes.Status400BadRequest,
            _ => null
        };

        if (status is null)
        {
            return false;
        }

        var problem = new ProblemDetails { Status = status, Detail = exception.Message };
        if (exception is InvalidStatementException { Reason: var reason })
        {
            problem.Extensions["reason"] = WireNames.Of(reason);
        }

        httpContext.Response.StatusCode = status.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem
        });
    }
}
