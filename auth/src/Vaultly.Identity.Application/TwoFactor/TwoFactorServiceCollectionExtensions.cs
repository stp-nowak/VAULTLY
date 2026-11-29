using Microsoft.Extensions.DependencyInjection;

namespace Vaultly.Identity.Application.TwoFactor;

public static class TwoFactorServiceCollectionExtensions
{
    /// <summary>Makes a two-factor method available; every <c>TwoFactorMethod</c> needs exactly one provider.</summary>
    public static IServiceCollection AddTwoFactorMethod<TProvider>(this IServiceCollection services)
        where TProvider : class, ITwoFactorMethodProvider
        => services.AddScoped<ITwoFactorMethodProvider, TProvider>();
}
