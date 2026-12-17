using MediatR;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Vaultly.Transactions.Application.Features.Categories.CategorizeExisting;

namespace Vaultly.Transactions.Infrastructure.Categories;

/// <summary>
/// Once after startup, gives a category to the transactions recorded before categories. A failure is only logged: they
/// stay <c>other</c> and are tried again at the next start.
/// </summary>
internal sealed class ExistingTransactionsCategorizer(
    IServiceScopeFactory scopes,
    ILogger<ExistingTransactionsCategorizer> logger) : BackgroundService
{
    private const int BatchSize = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await CategorizeBatchAsync(stoppingToken) > 0)
            {
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Categorizing the existing transactions failed; the rest is tried again at the next start");
        }
    }

    private async Task<int> CategorizeBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CategorizeExistingCommand(BatchSize), cancellationToken);
    }
}
