using Microsoft.Extensions.DependencyInjection;

using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Application.TwoFactor.Email;

namespace Vaultly.Identity.Application;

/// <summary>
/// Dependency injection helpers for the application layer.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers application services and MediatR handlers.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(config =>
            config.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        // Registered clients are static configuration: parse and validate them once.
        services.AddSingleton<IClientRegistry, ClientRegistry>();
        services.AddScoped<SignInMethodCatalog>();
        services.AddScoped<SignInGate>();
        services.AddScoped<TwoFactorMethods>();
        services.AddTwoFactorMethod<EmailCodeProvider>();

        return services;
    }
}
