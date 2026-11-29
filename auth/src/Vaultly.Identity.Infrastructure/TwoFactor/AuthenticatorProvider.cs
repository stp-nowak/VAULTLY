using System.Text.Json;

using OtpNet;

using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Infrastructure.TwoFactor;

/// <summary>
/// Codes from an authenticator app (TOTP, RFC 6238: SHA-1, 30-second steps, 6 digits), accepted one step early or
/// late for clock drift. A code's time step is remembered so the same code never works twice.
/// </summary>
public sealed class AuthenticatorProvider(ISecretProtector secretProtector) : ITwoFactorMethodProvider
{
    public const int CodeLength = 6;

    /// <summary>The name apps show next to the code.</summary>
    public const string Issuer = "Vaultly";

    /// <summary>160 bits, the key length RFC 4226 recommends for SHA-1.</summary>
    private const int KeyBytes = 20;

    private static readonly VerificationWindow ClockDrift = new(previous: 1, future: 1);

    private readonly ISecretProtector _secretProtector = secretProtector;

    public TwoFactorMethod Method => TwoFactorMethod.Authenticator;

    public bool IssuesRecoveryCodes => true;

    public Task<TwoFactorStep> StartSetupAsync(User user, CancellationToken cancellationToken)
    {
        var state = Write(new AuthenticatorState(Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(KeyBytes)), LastTimeStep: 0));
        return Task.FromResult(new TwoFactorStep(state, DescribeSetup(user, state), ResendInterval: null));
    }

    public TwoFactorPrompt DescribeSetup(User user, ProtectedState? setupState)
    {
        var key = Read(setupState)?.Secret ?? throw new TwoFactorSetupExpiredException();
        return TwoFactorPrompt.ScanQrCode(KeyUri(user.Email.Value, key), key);
    }

    public TwoFactorCheck CheckSetup(ProtectedState? setupState, string code, DateTimeOffset now)
        => Check(setupState, stepState: null, code, now);

    public Task<TwoFactorStep> StartChallengeAsync(User user, TwoFactorCredential credential, CancellationToken cancellationToken)
        => Task.FromResult(new TwoFactorStep(State: null, Describe(user), ResendInterval: null));

    public TwoFactorPrompt Describe(User user) => TwoFactorPrompt.EnterGeneratedCode;

    public TwoFactorCheck Check(ProtectedState? credentialState, ProtectedState? stepState, string code, DateTimeOffset now)
    {
        var typed = OneTimeCodes.Normalize(code);
        if (typed.Length != CodeLength || !typed.All(char.IsAsciiDigit) || Read(credentialState) is not { } state)
        {
            return TwoFactorCheck.Failed;
        }

        var totp = new Totp(Base32Encoding.ToBytes(state.Secret));
        if (!totp.VerifyTotp(now.UtcDateTime, typed, out var timeStep, ClockDrift) || timeStep <= state.LastTimeStep)
        {
            return TwoFactorCheck.Failed;
        }

        return TwoFactorCheck.Passed(Write(state with { LastTimeStep = timeStep }));
    }

    /// <summary>The Key URI Format apps read from QR codes (Google Authenticator's de facto standard).</summary>
    internal static string KeyUri(string account, string key)
    {
        var label = Uri.EscapeDataString($"{Issuer}:{account}");
        return $"otpauth://totp/{label}?secret={key}&issuer={Uri.EscapeDataString(Issuer)}&algorithm=SHA1&digits={CodeLength}&period=30";
    }

    private AuthenticatorState? Read(ProtectedState? state)
        => state is not null && _secretProtector.Unprotect(state) is { } json
            ? JsonSerializer.Deserialize<AuthenticatorState>(json)
            : null;

    private ProtectedState Write(AuthenticatorState state) => _secretProtector.Protect(JsonSerializer.Serialize(state));

    /// <param name="Secret">The shared key, Base32 as the user's app shows it.</param>
    /// <param name="LastTimeStep">The time step of the last accepted code.</param>
    private sealed record AuthenticatorState(string Secret, long LastTimeStep);
}
