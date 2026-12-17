using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Vaultly.Transactions.Application.Features.Categories;
using Vaultly.Transactions.Application.Features.StatementImports;

namespace Vaultly.Transactions.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(config => config.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddScoped<AutomaticCategories>();
        services.AddScoped<StatementPlanner>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
