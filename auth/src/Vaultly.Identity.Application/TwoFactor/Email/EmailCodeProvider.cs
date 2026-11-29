using Microsoft.Extensions.Options;

using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Application.TwoFactor.Email;

/// <summary>
/// A 6-digit code emailed to the account's address for every step; it lives as long as the step. Turning it on
/// proves the inbox works with a code too.
/// </summary>
public sealed class EmailCodeProvider(
    IEmailQueue emailQueue,
    IOneTimeCodeGenerator codeGenerator,
    ISecretProtector secretProtector,
    IOptions<IdentityOptions> identityOptions) : ITwoFactorMethodProvider
{
    public const int CodeLength = 6;

    public static readonly TimeSpan ResendInterval = TimeSpan.FromMinutes(1);

    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly IOneTimeCodeGenerator _codeGenerator = codeGenerator;
    private readonly ISecretProtector _secretProtector = secretProtector;
    private readonly IdentityOptions _identityOptions = identityOptions.Value;

    public TwoFactorMethod Method => TwoFactorMethod.Email;

    public bool IssuesRecoveryCodes => false;

    public Task<TwoFactorStep> StartSetupAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(SendCode(user));

    public TwoFactorPrompt DescribeSetup(User user, ProtectedState? setupState) => Describe(user);

    public TwoFactorCheck CheckSetup(ProtectedState? setupState, string code, DateTimeOffset now)
        => Check(credentialState: null, setupState, code, now);

    public Task<TwoFactorStep> StartChallengeAsync(User user, TwoFactorCredential credential, CancellationToken cancellationToken)
        => Task.FromResult(SendCode(user));

    public TwoFactorPrompt Describe(User user) => TwoFactorPrompt.CodeSentTo(EmailMask.Hide(user.Email));

    public TwoFactorCheck Check(ProtectedState? credentialState, ProtectedState? stepState, string code, DateTimeOffset now)
        => stepState is not null && _secretProtector.Unprotect(stepState) is { } expected && OneTimeCodes.Matches(expected, code)
            ? TwoFactorCheck.Passed(credentialState)
            : TwoFactorCheck.Failed;

    private TwoFactorStep SendCode(User user)
    {
        var code = _codeGenerator.GenerateDigits(CodeLength);
        _emailQueue.Enqueue(VerificationCodeEmail.Compose(user, code, TimeSpan.FromMinutes(_identityOptions.TwoFactorChallengeTtlMinutes)));
        return new TwoFactorStep(_secretProtector.Protect(code), Describe(user), ResendInterval);
    }
}
