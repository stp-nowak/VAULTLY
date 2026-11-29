using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.TwoFactor;

/// <summary>The registered two-factor method providers, by method.</summary>
public sealed class TwoFactorMethods(IEnumerable<ITwoFactorMethodProvider> providers)
{
    private readonly IReadOnlyDictionary<TwoFactorMethod, ITwoFactorMethodProvider> _providers = providers.ToDictionary(x => x.Method);

    public IReadOnlyCollection<TwoFactorMethod> Available => _providers.Keys.Order().ToList();

    public ITwoFactorMethodProvider For(TwoFactorMethod method)
        => _providers.TryGetValue(method, out var provider)
            ? provider
            : throw new InvalidOperationException($"No provider is registered for two-factor method {method}.");
}
