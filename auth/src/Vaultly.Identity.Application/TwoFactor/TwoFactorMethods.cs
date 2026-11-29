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

    /// <summary>
    /// The enabled method the user's recovery codes back up (the default when it gives codes); <c>null</c> when none
    /// of them gives codes, so the user should have none.
    /// </summary>
    public TwoFactorMethod? RecoveryCodesMethod(IReadOnlyCollection<TwoFactorMethod> enabledMethods, TwoFactorMethod? defaultMethod)
        => enabledMethods
            .Where(method => For(method).IssuesRecoveryCodes)
            .OrderBy(method => method != defaultMethod)
            .ThenBy(method => method)
            .Select(method => (TwoFactorMethod?)method)
            .FirstOrDefault();
}
