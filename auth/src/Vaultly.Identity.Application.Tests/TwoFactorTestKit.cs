using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.TwoFactorSetups;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.Tests;

/// <summary>
/// An authenticator stand-in: accepts <see cref="Code"/>, marks the credential state as used like an authenticator
/// would, and sets up with <see cref="SetupState"/> as the new key.
/// </summary>
internal sealed class FakeAppProvider : ITwoFactorMethodProvider
{
    public const string Code = "246810";
    public const string SetupKey = "NEWKEY";

    public static readonly ProtectedState SetupState = new("app-setup");

    public TwoFactorMethod Method => TwoFactorMethod.Authenticator;

    public bool IssuesRecoveryCodes => true;

    public Task<TwoFactorStep> StartSetupAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(new TwoFactorStep(SetupState, DescribeSetup(user, SetupState), null));

    public TwoFactorPrompt DescribeSetup(User user, ProtectedState? setupState)
        => TwoFactorPrompt.ScanQrCode($"otpauth://totp/{user.Email.Value}", SetupKey);

    public TwoFactorCheck CheckSetup(ProtectedState? setupState, string code, DateTimeOffset now)
        => code == Code ? TwoFactorCheck.Passed(new ProtectedState($"{setupState!.Value}:confirmed")) : TwoFactorCheck.Failed;

    public Task<TwoFactorStep> StartChallengeAsync(User user, TwoFactorCredential credential, CancellationToken cancellationToken)
        => Task.FromResult(new TwoFactorStep(null, TwoFactorPrompt.EnterGeneratedCode, null));

    public TwoFactorPrompt Describe(User user) => TwoFactorPrompt.EnterGeneratedCode;

    public TwoFactorCheck Check(ProtectedState? credentialState, ProtectedState? stepState, string code, DateTimeOffset now)
        => code == Code ? TwoFactorCheck.Passed(new ProtectedState($"{credentialState!.Value}:used")) : TwoFactorCheck.Failed;
}

internal sealed class PlainSecretProtector : ISecretProtector
{
    public ProtectedState Protect(string secret) => new($"protected:{secret}");

    public string? Unprotect(ProtectedState state)
        => state.Value.StartsWith("protected:", StringComparison.Ordinal) ? state.Value["protected:".Length..] : null;
}

internal sealed class InMemoryTwoFactorSetups : ITwoFactorSetupRepository
{
    public List<TwoFactorSetup> Items { get; } = [];

    public void Add(TwoFactorSetup setup) => Items.Add(setup);

    public Task<TwoFactorSetup?> GetAsync(UserId userId, TwoFactorMethod method, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(x => x.UserId == userId && x.Method == method));
}

internal sealed class InMemoryTwoFactorConfirmations : ITwoFactorConfirmationRepository
{
    public List<TwoFactorConfirmation> Items { get; } = [];

    public void Add(TwoFactorConfirmation confirmation) => Items.Add(confirmation);

    public Task<TwoFactorConfirmation?> GetLatestAsync(UserId userId, SessionId sessionId, CancellationToken cancellationToken)
        => Task.FromResult(Items.Where(x => x.UserId == userId && x.SessionId == sessionId).OrderByDescending(x => x.CreatedAt).FirstOrDefault());
}
