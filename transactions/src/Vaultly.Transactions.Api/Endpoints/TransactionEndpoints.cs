using System.Security.Claims;

using MediatR;

using Microsoft.AspNetCore.Http.HttpResults;

using Vaultly.Core;
using Vaultly.Core.Authentication;
using Vaultly.Transactions.Api.Contracts;
using Vaultly.Transactions.Application.Features.Categories.ChangeCategory;
using Vaultly.Transactions.Application.Features.Transactions;
using Vaultly.Transactions.Application.Features.Transactions.ChangeNote;
using Vaultly.Transactions.Application.Features.Transactions.ChangeTransaction;
using Vaultly.Transactions.Application.Features.Transactions.DeleteTransaction;
using Vaultly.Transactions.Application.Features.Transactions.GetTransaction;
using Vaultly.Transactions.Application.Features.Transactions.GetTransactions;
using Vaultly.Transactions.Application.Features.Transactions.RecordTransaction;
using Vaultly.Transactions.Domain.Categories;

namespace Vaultly.Transactions.Api.Endpoints;

/// <summary>
/// The signed-in user's transactions; another user's transaction answers 404. A change that Accounts has to apply to
/// the balance answers 202: the transaction is pending until it does.
/// </summary>
public static class TransactionEndpoints
{
    public static IEndpointRouteBuilder MapTransactionEndpoints(this IEndpointRouteBuilder app)
    {
        var transactions = app.MapGroup("/transactions");
        transactions.MapGet("", GetTransactionsAsync);
        transactions.MapPost("", RecordTransactionAsync);
        transactions.MapGet("/{id:guid}", GetTransactionAsync);
        transactions.MapPut("/{id:guid}", ChangeTransactionAsync);
        transactions.MapPut("/{id:guid}/category", ChangeCategoryAsync);
        transactions.MapPut("/{id:guid}/note", ChangeNoteAsync);
        transactions.MapDelete("/{id:guid}", DeleteTransactionAsync);
        return app;
    }

    internal static async Task<Ok<TransactionPageDto>> GetTransactionsAsync(
        ClaimsPrincipal user,
        ISender sender,
        CancellationToken cancellationToken,
        Guid? accountId = null,
        DateOnly? from = null,
        DateOnly? to = null,
        string? category = null,
        string? cursor = null,
        int? limit = null)
        => TypedResults.Ok(await sender.Send(
            new GetTransactionsQuery(user.GetUserId(), accountId, from, to, ReadCategory(category), cursor, limit), cancellationToken));

    internal static async Task<Created<TransactionDto>> RecordTransactionAsync(
        RecordTransactionRequest request, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
    {
        var ownerId = user.GetUserId();
        var transactionId = await sender.Send(
            new RecordTransactionCommand(ownerId, request.AccountId, request.Amount, request.BookedOn, request.Description, request.Note, request.Category),
            cancellationToken);
        var transaction = await sender.Send(new GetTransactionQuery(ownerId, transactionId), cancellationToken);
        return TypedResults.Created($"/transactions/{transactionId}", transaction);
    }

    internal static async Task<Ok<TransactionDto>> GetTransactionAsync(
        Guid id, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
        => TypedResults.Ok(await sender.Send(new GetTransactionQuery(user.GetUserId(), id), cancellationToken));

    internal static async Task<Results<Accepted, NoContent>> ChangeTransactionAsync(
        Guid id, ChangeTransactionRequest request, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
    {
        var pending = await sender.Send(
            new ChangeTransactionCommand(user.GetUserId(), id, request.Amount, request.BookedOn, request.Description, request.Note, request.Category),
            cancellationToken);
        return pending ? TypedResults.Accepted($"/transactions/{id}") : TypedResults.NoContent();
    }

    internal static async Task<NoContent> ChangeCategoryAsync(
        Guid id, ChangeCategoryRequest request, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(
            new ChangeCategoryCommand(user.GetUserId(), id, request.Category, request.ApplyToCounterparty), cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> ChangeNoteAsync(
        Guid id, ChangeNoteRequest request, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new ChangeNoteCommand(user.GetUserId(), id, request.Note), cancellationToken);
        return TypedResults.NoContent();
    }

    internal static async Task<Results<Accepted, NoContent>> DeleteTransactionAsync(
        Guid id, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
    {
        var pending = await sender.Send(new DeleteTransactionCommand(user.GetUserId(), id), cancellationToken);
        return pending ? TypedResults.Accepted($"/transactions/{id}") : TypedResults.NoContent();
    }

    private static TransactionCategory? ReadCategory(string? category)
    {
        if (string.IsNullOrEmpty(category))
        {
            return null;
        }

        return WireNames.TryParse<TransactionCategory>(category, out var known)
            ? known
            : throw new InvalidValueException("Unknown transaction category.");
    }
}
