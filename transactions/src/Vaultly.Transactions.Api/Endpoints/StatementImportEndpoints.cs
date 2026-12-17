using System.Security.Claims;

using MediatR;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Vaultly.Core.Authentication;
using Vaultly.Transactions.Application.Features.StatementImports;
using Vaultly.Transactions.Application.Features.StatementImports.GetImport;
using Vaultly.Transactions.Application.Features.StatementImports.GetImports;
using Vaultly.Transactions.Application.Features.StatementImports.ImportStatement;
using Vaultly.Transactions.Application.Features.StatementImports.PreviewImport;
using Vaultly.Transactions.Application.Features.StatementImports.RevertImport;

namespace Vaultly.Transactions.Api.Endpoints;

/// <summary>
/// Bank statements imported into the signed-in user's manual accounts. The preview saves nothing: the client sends the
/// same file again to import it.
/// </summary>
public static class StatementImportEndpoints
{
    // Room for the other form fields, so a file that is slightly too large gets a readable answer instead of a 413.
    private const long MaxRequestBytes = StatementPlanner.MaxFileBytes + 1024 * 1024;
    private const int MaxFormValues = StatementPlanner.MaxTransactions + 10;

    public static IEndpointRouteBuilder MapStatementImportEndpoints(this IEndpointRouteBuilder app)
    {
        var imports = app.MapGroup("/transactions/imports");
        imports.MapGet("", GetImportsAsync);
        imports.MapGet("/{id:guid}", GetImportAsync);
        imports.MapPost("/{id:guid}/revert", RevertImportAsync);
        AcceptFile(imports.MapPost("/preview", PreviewImportAsync));
        AcceptFile(imports.MapPost("", ImportStatementAsync));
        return app;
    }

    internal static async Task<Ok<IReadOnlyList<StatementImportDto>>> GetImportsAsync(
        ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken, Guid? accountId = null)
        => TypedResults.Ok(await sender.Send(new GetImportsQuery(user.GetUserId(), accountId), cancellationToken));

    internal static async Task<Ok<StatementImportDto>> GetImportAsync(
        Guid id, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
        => TypedResults.Ok(await sender.Send(new GetImportQuery(user.GetUserId(), id), cancellationToken));

    internal static async Task<Ok<StatementPreviewDto>> PreviewImportAsync(
        [FromForm] Guid accountId, IFormFile file, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
        => TypedResults.Ok(await sender.Send(
            new PreviewImportQuery(user.GetUserId(), accountId, await ReadAsync(file, cancellationToken)), cancellationToken));

    internal static async Task<Created<StatementImportDto>> ImportStatementAsync(
        [FromForm] Guid accountId,
        IFormFile file,
        [FromForm] int[]? includedLines,
        ClaimsPrincipal user,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var ownerId = user.GetUserId();
        var importId = await sender.Send(
            new ImportStatementCommand(ownerId, accountId, await ReadAsync(file, cancellationToken), includedLines ?? []),
            cancellationToken);
        var import = await sender.Send(new GetImportQuery(ownerId, importId), cancellationToken);
        return TypedResults.Created($"/transactions/imports/{importId}", import);
    }

    internal static async Task<Accepted> RevertImportAsync(
        Guid id, ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new RevertImportCommand(user.GetUserId(), id), cancellationToken);
        return TypedResults.Accepted($"/transactions/imports/{id}");
    }

    // The gateway's bearer token authenticates every request, so there is no cookie to forge one with.
    private static void AcceptFile(RouteHandlerBuilder endpoint)
        => endpoint
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .WithFormOptions(valueCountLimit: MaxFormValues);

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }
}
