using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Serilog;

using Vaultly.Core;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Features.TwoFactorSignIn;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.OpenSignInChallenge;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.RedeemSignInRecoveryCode;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.StartSignInStep;
using Vaultly.Identity.Application.Features.TwoFactorSignIn.VerifySignInStep;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Application.TwoFactor.Email;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.AuthorizationRequests.Clients;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class TwoFactorSignInHandlerTests
{
    private const string Callback = "https://app.test/api/auth/callback";
    private const string ChallengeToken = "challenge-token";
    private const string AppCode = "246810";
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private Mock<IAuthorizationRequestRepository> _requests = null!;
    private Mock<IUserRepository> _users = null!;
    private Mock<ISessionRepository> _sessions = null!;
    private Mock<IUnitOfWork> _unitOfWork = null!;
    private Mock<ITokenGenerator> _tokenGenerator = null!;
    private InMemoryKnownDevices _devices = null!;
    private InMemoryTwoFactorChallenges _challenges = null!;
    private List<EmailMessage> _emails = null!;
    private AuthorizationRequest _request = null!;
    private User _user = null!;
    private TwoFactorChallenge _challenge = null!;
    private Session? _startedSession;

    [SetUp]
    public void SetUp()
    {
        _requests = new Mock<IAuthorizationRequestRepository>();
        _users = new Mock<IUserRepository>();
        _sessions = new Mock<ISessionRepository>();
        _unitOfWork = new Mock<IUnitOfWork>();
        _tokenGenerator = new Mock<ITokenGenerator>();
        _tokenGenerator.SetupSequence(x => x.GenerateToken(32)).Returns("sso-token").Returns("auth-code").Returns("device-token");
        _devices = new InMemoryKnownDevices();
        _challenges = new InMemoryTwoFactorChallenges();
        _emails = [];
        _startedSession = null;
        _sessions.Setup(x => x.Add(It.IsAny<Session>())).Callback<Session>(x => _startedSession = x);

        _request = AuthorizationRequest.Create(
            new ClientId("vaultly-web"), new RedirectUri(Callback), new ClientState("client-state"),
            new CodeChallenge("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM"), Now, Now.AddMinutes(10));
        _requests.Setup(x => x.GetByIdAsync(_request.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_request);

        _user = User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now);
        _user.EnableTwoFactor(TwoFactorMethod.Authenticator, new ProtectedState("app-secret"), Now);
        _user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        _user.ReplaceRecoveryCodes([new TokenHash("hash:ABCDE23456")]);
        _users.Setup(x => x.GetByIdAsync(_user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_user);

        _challenge = TwoFactorChallenge.Issue(
            _user.Id, _request.Id, new AuthMethod("password"), new TokenHash($"hash:{ChallengeToken}"), Now, Now.AddMinutes(10));
        _challenges.Add(_challenge);
    }

    [Test]
    public async Task Open_StartsTheDefaultMethodAndDescribesIt()
    {
        var result = await Open();

        Assert.Multiple(() =>
        {
            Assert.That(result.Completed, Is.Null);
            Assert.That(result.Challenge!.ActiveMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.That(result.Challenge.DefaultMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.That(result.Challenge.Methods, Is.EqualTo(new[] { TwoFactorMethod.Authenticator, TwoFactorMethod.Email }));
            Assert.That(result.Challenge.Prompt, Is.EqualTo(TwoFactorPrompt.EnterGeneratedCode));
            Assert.That(result.Challenge.ResendAvailableAt, Is.Null);
            Assert.That(result.Challenge.RecoveryCodes, Is.True);
            Assert.That(_startedSession, Is.Null);
        });
    }

    [Test]
    public async Task Open_WithEmailAsDefault_SendsTheCodeOnlyOnce()
    {
        _user.ChooseDefaultTwoFactorMethod(TwoFactorMethod.Email);

        var first = await Open();
        await Open();

        Assert.Multiple(() =>
        {
            Assert.That(first.Challenge!.Prompt, Is.EqualTo(TwoFactorPrompt.CodeSentTo("a***@example.com")));
            Assert.That(first.Challenge.ResendAvailableAt, Is.EqualTo(Now + EmailCodeProvider.ResendInterval));
            Assert.That(_emails, Has.Count.EqualTo(1));
            Assert.That(_emails[0].TextBody, Does.Contain("123456"));
            Assert.That(_emails[0].Subject, Does.Not.Contain("123456"));
        });
    }

    [Test]
    public async Task Open_OnATrustedBrowser_FinishesTheSignInWithoutACode()
    {
        var device = KnownDevice.Register(_user.Id, new TokenHash("hash:my-device"), Now.AddDays(-1));
        device.TrustForTwoFactor(Now.AddDays(10));
        _devices.Add(device);

        var result = await Open(deviceToken: "my-device");

        Assert.Multiple(() =>
        {
            Assert.That(result.Completed!.RedirectUrl, Does.StartWith(Callback));
            Assert.That(result.Completed.DeviceToken, Is.EqualTo("my-device"));
            Assert.That(_challenge.PassedAt, Is.EqualTo(Now));
            Assert.That(_startedSession!.SecondFactorVerified, Is.False);
            Assert.That(_request.IsCompleted, Is.True);
        });
    }

    [TestCase(null)]
    [TestCase("someone-elses-token")]
    public void Open_WithoutTheChallengeCookie_IsRefused(string? token)
        => Assert.ThrowsAsync<TwoFactorChallengeExpiredException>(() => CreateOpenHandler().Handle(
            new OpenSignInChallengeCommand(_request.Id.Value, token, null, null, null), CancellationToken.None));

    [Test]
    public void Open_AfterTheChallengeExpired_IsRefused()
        => Assert.ThrowsAsync<TwoFactorChallengeExpiredException>(() => CreateOpenHandler(Now.AddMinutes(11)).Handle(
            new OpenSignInChallengeCommand(_request.Id.Value, ChallengeToken, null, null, null), CancellationToken.None));

    [Test]
    public async Task StartStep_SwitchesToAnotherMethodAndBackWithoutANewCode()
    {
        await Open();

        var email = await StartStep(TwoFactorMethod.Email);
        var app = await StartStep(TwoFactorMethod.Authenticator);
        var emailAgain = await StartStep(TwoFactorMethod.Email);

        Assert.Multiple(() =>
        {
            Assert.That(email.ActiveMethod, Is.EqualTo(TwoFactorMethod.Email));
            Assert.That(app.ActiveMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.That(emailAgain.ActiveMethod, Is.EqualTo(TwoFactorMethod.Email));
            Assert.That(_emails, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task StartStep_Resend_WaitsForTheResendTime()
    {
        await Open();
        await StartStep(TwoFactorMethod.Email);

        Assert.ThrowsAsync<TwoFactorResendTooSoonException>(() => StartStep(TwoFactorMethod.Email, resend: true));
        await StartStep(TwoFactorMethod.Email, resend: true, now: Now + EmailCodeProvider.ResendInterval);

        Assert.That(_emails, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task StartStep_ForAMethodTheUserDoesNotHave_IsRefused()
    {
        _user.DisableTwoFactor(TwoFactorMethod.Email);
        await Open();

        Assert.ThrowsAsync<TwoFactorMethodNotEnabledException>(() => StartStep(TwoFactorMethod.Email));
    }

    [Test]
    public async Task Verify_WithTheRightCode_FinishesTheSignInAsMultiFactor()
    {
        await Open();

        var result = await CreateVerifyHandler().Handle(Verify(AppCode, trustDevice: false), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.RedirectUrl, Is.EqualTo($"{Callback}?code=auth-code&state=client-state"));
            Assert.That(result.SsoToken, Is.EqualTo("sso-token"));
            Assert.That(result.DeviceToken, Is.EqualTo("device-token"));
            Assert.That(_startedSession!.SecondFactorVerified, Is.True);
            Assert.That(_startedSession.AuthMethod, Is.EqualTo(new AuthMethod("password")));
            Assert.That(_challenge.PassedAt, Is.EqualTo(Now));
            Assert.That(_user.GetTwoFactorCredential(TwoFactorMethod.Authenticator).State, Is.EqualTo(new ProtectedState("app-secret:used")));
            Assert.That(_devices.Items.Single().IsTrustedForTwoFactor(Now), Is.False);
        });
    }

    [Test]
    public async Task Verify_WithTrustDevice_LetsThisBrowserSkipTheStepFor30Days()
    {
        await Open();

        await CreateVerifyHandler().Handle(Verify(AppCode, trustDevice: true), CancellationToken.None);

        var device = _devices.Items.Single();
        Assert.Multiple(() =>
        {
            Assert.That(device.TwoFactorTrustedUntil, Is.EqualTo(Now.AddDays(30)));
            Assert.That(device.UserId, Is.EqualTo(_user.Id));
        });
    }

    [Test]
    public async Task Verify_TheEmailedCode()
    {
        await Open();
        await StartStep(TwoFactorMethod.Email);

        var result = await CreateVerifyHandler().Handle(Verify(" 123 456 ", trustDevice: false), CancellationToken.None);

        Assert.That(result.RedirectUrl, Does.StartWith(Callback));
    }

    [Test]
    public async Task Verify_WithAWrongCode_CountsTheAttemptWithoutSigningIn()
    {
        await Open();

        Assert.ThrowsAsync<TwoFactorCodeRejectedException>(() => CreateVerifyHandler().Handle(Verify("000000", false), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(_challenge.FailedAttempts, Is.EqualTo(1));
            Assert.That(_startedSession, Is.Null);
            Assert.That(_request.IsCompleted, Is.False);
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Test]
    public async Task Verify_AfterTooManyWrongCodes_EvenTheRightCodeIsRefused()
    {
        await Open();
        for (var attempt = 0; attempt < TwoFactorChallenge.MaxFailedAttempts; attempt++)
        {
            Assert.ThrowsAsync<TwoFactorCodeRejectedException>(() => CreateVerifyHandler().Handle(Verify("000000", false), CancellationToken.None));
        }

        Assert.ThrowsAsync<TwoFactorChallengeExpiredException>(() => CreateVerifyHandler().Handle(Verify(AppCode, false), CancellationToken.None));
        Assert.That(_startedSession, Is.Null);
    }

    [Test]
    public async Task RecoveryCode_FinishesTheSignInOnce()
    {
        await Open();

        var result = await CreateRecoveryHandler().Handle(Recovery("abcde-23456"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.RedirectUrl, Does.StartWith(Callback));
            Assert.That(_user.UnusedRecoveryCodes, Is.Zero);
            Assert.That(_startedSession!.SecondFactorVerified, Is.True);
        });
    }

    [Test]
    public async Task RecoveryCode_ThatIsWrong_CountsTheAttempt()
    {
        await Open();

        Assert.ThrowsAsync<TwoFactorCodeRejectedException>(() => CreateRecoveryHandler().Handle(Recovery("ZZZZZ-ZZZZZ"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(_challenge.FailedAttempts, Is.EqualTo(1));
            Assert.That(_user.UnusedRecoveryCodes, Is.EqualTo(1));
        });
    }

    private Task<OpenSignInChallengeResult> Open(string? deviceToken = null)
        => CreateOpenHandler().Handle(
            new OpenSignInChallengeCommand(_request.Id.Value, ChallengeToken, deviceToken, "browser", "203.0.113.7"), CancellationToken.None);

    private Task<TwoFactorChallengeDto> StartStep(TwoFactorMethod method, bool resend = false, DateTimeOffset? now = null)
        => new StartSignInStepHandler(_challenges, _requests.Object, _users.Object, _unitOfWork.Object, TokenHasher(), Methods(), new FixedTime(now ?? Now))
            .Handle(new StartSignInStepCommand(_request.Id.Value, ChallengeToken, method, resend), CancellationToken.None);

    private VerifySignInStepCommand Verify(string code, bool trustDevice)
        => new(_request.Id.Value, ChallengeToken, code, trustDevice, null, "browser", "203.0.113.7");

    private RedeemSignInRecoveryCodeCommand Recovery(string code)
        => new(_request.Id.Value, ChallengeToken, code, false, null, "browser", "203.0.113.7");

    private OpenSignInChallengeHandler CreateOpenHandler(DateTimeOffset? now = null)
        => new(_challenges, _requests.Object, _users.Object, _devices, _unitOfWork.Object, TokenHasher(), Methods(), Gate(), new FixedTime(now ?? Now), Logger());

    private VerifySignInStepHandler CreateVerifyHandler()
        => new(_challenges, _requests.Object, _users.Object, _devices, _unitOfWork.Object, TokenHasher(), Methods(), Gate(), new FixedTime(Now), Logger());

    private RedeemSignInRecoveryCodeHandler CreateRecoveryHandler()
        => new(_challenges, _requests.Object, _users.Object, _devices, _unitOfWork.Object, TokenHasher(), Gate(), new FixedTime(Now), Logger());

    private SignInGate Gate() => SignInTestKit.Gate(_sessions.Object, _tokenGenerator.Object, TokenHasher(), Options(), _devices, _challenges);

    private TwoFactorMethods Methods()
    {
        var emailQueue = new Mock<IEmailQueue>();
        emailQueue.Setup(x => x.Enqueue(It.IsAny<EmailMessage>())).Callback<EmailMessage>(_emails.Add);
        var codes = new Mock<IOneTimeCodeGenerator>();
        codes.Setup(x => x.GenerateDigits(EmailCodeProvider.CodeLength)).Returns("123456");
        return new TwoFactorMethods([new FakeAppProvider(), new EmailCodeProvider(emailQueue.Object, codes.Object, new PlainSecretProtector(), Options())]);
    }

    private static IOptions<IdentityOptions> Options()
        => Microsoft.Extensions.Options.Options.Create(new IdentityOptions { AuthCodeTtlMinutes = 2, SsoSessionTtlHours = 12 });

    private static ILogger Logger() => new LoggerConfiguration().CreateLogger();

    private static ITokenHasher TokenHasher()
    {
        var hasher = new Mock<ITokenHasher>();
        hasher.Setup(x => x.HashToken(It.IsAny<string>())).Returns<string>(value => $"hash:{value}");
        return hasher.Object;
    }

    /// <summary>Accepts <see cref="AppCode"/> and marks the credential state as used, like an authenticator would.</summary>
    private sealed class FakeAppProvider : ITwoFactorMethodProvider
    {
        public TwoFactorMethod Method => TwoFactorMethod.Authenticator;

        public bool IssuesRecoveryCodes => true;

        public Task<TwoFactorStep> StartChallengeAsync(User user, TwoFactorCredential credential, CancellationToken cancellationToken)
            => Task.FromResult(new TwoFactorStep(null, TwoFactorPrompt.EnterGeneratedCode, null));

        public TwoFactorPrompt Describe(User user) => TwoFactorPrompt.EnterGeneratedCode;

        public TwoFactorCheck Check(ProtectedState? credentialState, ProtectedState? stepState, string code, DateTimeOffset now)
            => code == AppCode ? TwoFactorCheck.Passed(new ProtectedState($"{credentialState!.Value}:used")) : TwoFactorCheck.Failed;
    }
}

internal sealed class PlainSecretProtector : ISecretProtector
{
    public ProtectedState Protect(string secret) => new($"protected:{secret}");

    public string? Unprotect(ProtectedState state)
        => state.Value.StartsWith("protected:", StringComparison.Ordinal) ? state.Value["protected:".Length..] : null;
}
