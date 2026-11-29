using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Serilog;

using Vaultly.Core;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Features.Authorization.GetAuthorizationRequest;
using Vaultly.Identity.Application.Features.ExternalLogin;
using Vaultly.Identity.Application.Features.ExternalLogin.HandleOAuthCallback;
using Vaultly.Identity.Application.Features.Passwords.RegisterWithPassword;
using Vaultly.Identity.Application.Features.Passwords.SignInWithPassword;
using Vaultly.Identity.Application.Features.SignInMethods;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.AuthorizationRequests.Clients;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.OAuthStates;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.ExternalIdentities;
using Vaultly.Identity.Domain.Users.Passwords;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Infrastructure.Security;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class PasswordSignInHandlerTests
{
    private const string Challenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    private const string Callback = "https://app.test/api/auth/callback";
    private const string GoodPassword = "correct horse battery staple";

    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly IdentityPasswordHasher Hasher = new();

    private Mock<IAuthorizationRequestRepository> _requests = null!;
    private Mock<IUserRepository> _users = null!;
    private Mock<ISessionRepository> _sessions = null!;
    private Mock<ISignInSettingsRepository> _settings = null!;
    private Mock<IUnitOfWork> _unitOfWork = null!;
    private Mock<ITokenGenerator> _tokenGenerator = null!;
    private InMemorySignInThrottles _throttles = null!;
    private InMemoryKnownDevices _devices = null!;
    private AuthorizationRequest _request = null!;
    private Session? _startedSession;
    private FakeCaptcha _captcha = null!;
    private InMemoryTwoFactorChallenges _challenges = null!;

    [SetUp]
    public void SetUp()
    {
        _requests = new Mock<IAuthorizationRequestRepository>();
        _users = new Mock<IUserRepository>();
        _sessions = new Mock<ISessionRepository>();
        _settings = new Mock<ISignInSettingsRepository>();
        _unitOfWork = new Mock<IUnitOfWork>();
        _tokenGenerator = new Mock<ITokenGenerator>();
        _tokenGenerator.SetupSequence(x => x.GenerateToken(32)).Returns("sso-token").Returns("auth-code").Returns("device-token");
        _throttles = new InMemorySignInThrottles();
        _devices = new InMemoryKnownDevices();
        _request = AuthorizationRequest.Create(
            new ClientId("vaultly-web"), new RedirectUri(Callback), new ClientState("client-state"), new CodeChallenge(Challenge), Now, Now.AddMinutes(10));
        _requests.Setup(x => x.GetByIdAsync(_request.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_request);
        _sessions.Setup(x => x.Add(It.IsAny<Session>())).Callback<Session>(x => _startedSession = x);
        _startedSession = null;
        _captcha = new FakeCaptcha();
        _challenges = new InMemoryTwoFactorChallenges();
    }

    [Test]
    public async Task SignIn_WithTheRightPassword_StartsAPasswordSessionAndRedirectsWithACode()
    {
        var user = UserWithPassword();
        await FailFromAddress(times: 1);

        var result = (await CreateSignInHandler().Handle(SignIn("ada@example.com", GoodPassword), CancellationToken.None)).Completed();

        Assert.Multiple(() =>
        {
            Assert.That(result.RedirectUrl, Is.EqualTo($"{Callback}?code=auth-code&state=client-state"));
            Assert.That(result.SsoToken, Is.EqualTo("sso-token"));
            Assert.That(_startedSession!.AuthMethod.Value, Is.EqualTo("password"));
            Assert.That(_startedSession.UserId, Is.EqualTo(user.Id));
            Assert.That(_throttles.Items, Is.Empty);
            Assert.That(_request.IsCompleted, Is.True);
            Assert.That(result.DeviceToken, Is.EqualTo("device-token"));
            Assert.That(_devices.Items.Single().UserId, Is.EqualTo(user.Id));
            Assert.That(_devices.Items.Single().TokenHash, Is.EqualTo(new TokenHash("hash:device-token")));
        });
    }

    [Test]
    public void SignIn_WithAWrongPassword_CountsTheFailureAgainstTheAddressAndRefuses()
    {
        var user = UserWithPassword();

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateSignInHandler().Handle(
            SignIn("ada@example.com", "wrong password here"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.InvalidCredentials));
            Assert.That(_throttles.Items.Single().UserId, Is.EqualTo(user.Id));
            Assert.That(_throttles.Items.Single().Source, Is.EqualTo(SignInSource.ForAddress("127.0.0.1")));
            Assert.That(_throttles.Items.Single().FailedCount, Is.EqualTo(1));
            Assert.That(_request.IsCompleted, Is.False);
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task SignIn_FromALockedAddress_RefusesEvenTheRightPassword()
    {
        UserWithPassword();
        await FailFromAddress(times: SignInThrottle.MaxFailures);

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateSignInHandler().Handle(
            SignIn("ada@example.com", GoodPassword), CancellationToken.None));

        Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.InvalidCredentials));
        _sessions.Verify(x => x.Add(It.IsAny<Session>()), Times.Never);
    }

    [Test]
    public async Task SignIn_FromAKnownDevice_IsNotPausedByFailuresFromElsewhere()
    {
        var user = UserWithPassword();
        var device = KnownDevice.Register(user.Id, new TokenHash("hash:my-device"), Now.AddDays(-30));
        _devices.Add(device);
        await FailFromAddress(times: SignInThrottle.MaxFailures);

        var result = (await CreateSignInHandler().Handle(SignIn("ada@example.com", GoodPassword, deviceToken: "my-device"), CancellationToken.None)).Completed();

        Assert.Multiple(() =>
        {
            Assert.That(_startedSession!.UserId, Is.EqualTo(user.Id));
            Assert.That(result.DeviceToken, Is.EqualTo("my-device"));
            Assert.That(device.LastUsedAt, Is.EqualTo(Now));
            Assert.That(_devices.Items, Has.Exactly(1).Items);
        });
    }

    [Test]
    public void SignIn_WithAWrongPasswordFromAKnownDevice_CountsAgainstThatDeviceOnly()
    {
        var user = UserWithPassword();
        var device = KnownDevice.Register(user.Id, new TokenHash("hash:my-device"), Now.AddDays(-30));
        _devices.Add(device);

        Assert.ThrowsAsync<PasswordSignInException>(() => CreateSignInHandler().Handle(
            SignIn("ada@example.com", "wrong password here", deviceToken: "my-device"), CancellationToken.None));

        Assert.That(_throttles.Items.Single().Source, Is.EqualTo(SignInSource.ForDevice(device.Id)));
    }

    [Test]
    public async Task SignIn_WithADeviceCookieThatIsNotThisUsers_CountsAsAnAddressAndIssuesANewCookie()
    {
        var user = UserWithPassword();
        _devices.Add(KnownDevice.Register(UserId.New(), new TokenHash("hash:someone-else"), Now));
        await FailFromAddress(times: SignInThrottle.MaxFailures, deviceToken: "someone-else");

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateSignInHandler().Handle(
            SignIn("ada@example.com", GoodPassword, deviceToken: "someone-else"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.InvalidCredentials));
            Assert.That(_throttles.Items.Single().Source, Is.EqualTo(SignInSource.ForAddress("127.0.0.1")));
            Assert.That(_devices.Items.Where(x => x.UserId == user.Id), Is.Empty);
        });
    }

    [TestCase("nobody@example.com", GoodPassword)]
    [TestCase("not-an-email", GoodPassword)]
    [TestCase("ada@example.com", "short")]
    public void SignIn_WithUnknownOrMalformedCredentials_RefusesTheSameWay(string email, string password)
    {
        UserWithPassword();

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateSignInHandler().Handle(SignIn(email, password), CancellationToken.None));

        Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.InvalidCredentials));
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void SignIn_ForAnAccountWithoutPassword_RefusesTheSameWay()
    {
        var user = User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), true, Now);
        _users.Setup(x => x.GetByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateSignInHandler().Handle(
            SignIn("ada@example.com", GoodPassword), CancellationToken.None));

        Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.InvalidCredentials));
    }

    [Test]
    public void SignIn_WhenPasswordSignInIsSwitchedOff_Throws()
    {
        UserWithPassword();
        SwitchPasswordOff();

        Assert.ThrowsAsync<InvalidOperationException>(() => CreateSignInHandler().Handle(
            SignIn("ada@example.com", GoodPassword), CancellationToken.None));
    }

    [Test]
    public async Task Register_CreatesAnUnverifiedUserAndSignsItIn()
    {
        User? created = null;
        _users.Setup(x => x.Add(It.IsAny<User>())).Callback<User>(x => created = x);

        var result = await CreateRegisterHandler().Handle(Register("Ada Lovelace", " Ada@Example.com "), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(created!.Email.Value, Is.EqualTo("ada@example.com"));
            Assert.That(created.EmailVerified, Is.False);
            Assert.That(Hasher.Verify(created.PasswordHash!, new Password(GoodPassword)), Is.EqualTo(PasswordVerification.Succeeded));
            Assert.That(_startedSession!.UserId, Is.EqualTo(created.Id));
            Assert.That(result.RedirectUrl, Does.StartWith(Callback));
            Assert.That(result.DeviceToken, Is.EqualTo("device-token"));
            Assert.That(_devices.Items.Single().UserId, Is.EqualTo(created.Id));
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Register_ChecksTheCaptchaWithTheClientAddress()
    {
        await CreateRegisterHandler().Handle(Register("Ada", "ada@example.com"), CancellationToken.None);

        Assert.That(_captcha.Checked, Is.EqualTo(new[] { ("captcha-token", "203.0.113.7") }));
    }

    [Test]
    public void Register_WithAnUnsolvedCaptcha_RefusesBeforeLookingAtTheAccount()
    {
        _captcha = new FakeCaptcha(solved: false);

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateRegisterHandler().Handle(Register("Ada", "ada@example.com"), CancellationToken.None));

        Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.CaptchaFailed));
        _users.Verify(x => x.GetByEmailAsync(It.IsAny<EmailAddress>(), It.IsAny<CancellationToken>()), Times.Never);
        _users.Verify(x => x.Add(It.IsAny<User>()), Times.Never);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void Register_WithAnEmailInUse_RefusesWithoutCreatingAUser()
    {
        UserWithPassword();

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateRegisterHandler().Handle(Register("Ada", "ada@example.com"), CancellationToken.None));

        Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.EmailTaken));
        _users.Verify(x => x.Add(It.IsAny<User>()), Times.Never);
    }

    [Test]
    public void Register_WithAWeakPassword_Throws()
        => Assert.ThrowsAsync<WeakPasswordException>(() => CreateRegisterHandler().Handle(
            new RegisterWithPasswordCommand(_request.Id.Value, "Ada", "ada@example.com", "short", "captcha-token", null, null),
            CancellationToken.None));

    [Test]
    public void Register_ForAnExpiredRequest_Throws()
    {
        var expired = AuthorizationRequest.Create(
            new ClientId("vaultly-web"), new RedirectUri(Callback), new ClientState("s"), new CodeChallenge(Challenge), Now.AddMinutes(-20), Now.AddMinutes(-10));
        _requests.Setup(x => x.GetByIdAsync(expired.Id, It.IsAny<CancellationToken>())).ReturnsAsync(expired);

        Assert.ThrowsAsync<AuthorizationRequestExpiredException>(() => CreateRegisterHandler().Handle(
            new RegisterWithPasswordCommand(expired.Id.Value, "Ada", "ada@example.com", GoodPassword, "captcha-token", null, null),
            CancellationToken.None));
    }

    [Test]
    public async Task SignIn_WithTwoFactorOn_IssuesAChallengeInsteadOfASession()
    {
        var user = UserWithPassword();
        user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        await FailFromAddress(times: 1);

        var result = await CreateSignInHandler().Handle(SignIn("ada@example.com", GoodPassword), CancellationToken.None);

        var required = (TwoFactorRequired)result;
        var challenge = _challenges.Items.Single();
        Assert.Multiple(() =>
        {
            Assert.That(required.AuthorizationRequestId, Is.EqualTo(_request.Id.Value));
            Assert.That(required.ExpiresAt, Is.EqualTo(Now.AddMinutes(10)));
            Assert.That(challenge.TokenHash, Is.EqualTo(new TokenHash($"hash:{required.ChallengeToken}")));
            Assert.That(challenge.UserId, Is.EqualTo(user.Id));
            Assert.That(challenge.AuthMethod, Is.EqualTo(new AuthMethod("password")));
            Assert.That(_startedSession, Is.Null);
            Assert.That(_request.IsCompleted, Is.False);
            Assert.That(_throttles.Items, Is.Empty);
        });
    }

    [Test]
    public async Task SignIn_WithTwoFactorOn_KeepsAnAlmostExpiredSignInOpenForTheSecondStep()
    {
        var user = UserWithPassword();
        user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        var late = new FixedTime(Now.AddMinutes(9));

        await new SignInWithPasswordHandler(_requests.Object, _users.Object, _devices, _throttles, _settings.Object, _unitOfWork.Object, Hasher,
                TokenHasher(), Gate(), late, Logger())
            .Handle(SignIn("ada@example.com", GoodPassword), CancellationToken.None);

        Assert.That(_request.ExpiresAt, Is.EqualTo(Now.AddMinutes(19)));
    }

    [Test]
    public async Task SignIn_WithTwoFactorOnFromATrustedBrowser_SkipsTheSecondStep()
    {
        var user = UserWithPassword();
        user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        var device = KnownDevice.Register(user.Id, new TokenHash("hash:my-device"), Now.AddDays(-30));
        device.TrustForTwoFactor(Now.AddDays(1));
        _devices.Add(device);

        var result = (await CreateSignInHandler().Handle(SignIn("ada@example.com", GoodPassword, deviceToken: "my-device"), CancellationToken.None)).Completed();

        Assert.Multiple(() =>
        {
            Assert.That(result.RedirectUrl, Does.StartWith(Callback));
            Assert.That(_startedSession!.SecondFactorVerified, Is.False);
            Assert.That(_challenges.Items, Is.Empty);
        });
    }

    [Test]
    public async Task ProviderSignIn_WithTwoFactorOn_IssuesAChallenge()
    {
        var user = User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now);
        user.LinkExternalIdentity(new ProviderId("google"), new ProviderUserId("google-subject"), user.Email, user.Name, Now);
        user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        _users.Setup(x => x.GetByExternalIdentityAsync(new ProviderId("google"), new ProviderUserId("google-subject"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        var oauthState = OAuthState.Create(new OAuthStateValue("state"), new CodeVerifier("verifier"), new Nonce("nonce"), Now.AddMinutes(5), _request.Id);
        var oauthStates = new Mock<IOAuthStateRepository>();
        oauthStates.Setup(x => x.GetByStateAsync(new OAuthStateValue("state"), It.IsAny<CancellationToken>())).ReturnsAsync(oauthState);
        var google = new Mock<IExternalOAuthProvider>();
        google.SetupGet(x => x.Id).Returns(new ProviderId("google"));
        google.SetupGet(x => x.IsConfigured).Returns(true);
        google.Setup(x => x.ExchangeCodeAsync("code", "verifier", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalIdentityInfo("google-subject", "ada@example.com", true, "Ada", "nonce"));

        var result = await new HandleOAuthCallbackHandler(
                oauthStates.Object, _requests.Object, _users.Object, _sessions.Object, _unitOfWork.Object, [google.Object],
                _settings.Object, Gate(), Clock(), Logger())
            .Handle(new HandleOAuthCallbackCommand("google", "code", "state", null, null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<TwoFactorRequired>());
            Assert.That(_challenges.Items.Single().AuthMethod, Is.EqualTo(new AuthMethod("google")));
            Assert.That(_startedSession, Is.Null);
        });
    }

    [Test]
    public async Task ProviderSignIn_ToAnUnverifiedPasswordAccount_RemovesThePasswordAndEndsItsSessions()
    {
        var squatter = User.RegisterWithPassword(new EmailAddress("ada@example.com"), new PersonName("Not Ada"), Hasher.Hash(new Password(GoodPassword)), Now);
        var squatterSession = Session.Create(squatter.Id, new AuthMethod("password"), null, null, new TokenHash("old"), Now, Now.AddHours(1));
        var oauthState = OAuthState.Create(new OAuthStateValue("state"), new CodeVerifier("verifier"), new Nonce("nonce"), Now.AddMinutes(5), _request.Id);
        var oauthStates = new Mock<IOAuthStateRepository>();
        oauthStates.Setup(x => x.GetByStateAsync(new OAuthStateValue("state"), It.IsAny<CancellationToken>())).ReturnsAsync(oauthState);
        _users.Setup(x => x.GetByEmailAsync(squatter.Email, It.IsAny<CancellationToken>())).ReturnsAsync(squatter);
        _sessions.Setup(x => x.GetActiveForUserAsync(squatter.Id, It.IsAny<CancellationToken>())).ReturnsAsync([squatterSession]);
        var google = new Mock<IExternalOAuthProvider>();
        google.SetupGet(x => x.Id).Returns(new ProviderId("google"));
        google.SetupGet(x => x.IsConfigured).Returns(true);
        google.Setup(x => x.ExchangeCodeAsync("code", "verifier", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalIdentityInfo("google-subject", "ada@example.com", true, "Ada Lovelace", "nonce"));

        await new HandleOAuthCallbackHandler(
            oauthStates.Object, _requests.Object, _users.Object, _sessions.Object, _unitOfWork.Object, [google.Object],
            _settings.Object, Gate(), Clock(), Logger())
            .Handle(new HandleOAuthCallbackCommand("google", "code", "state", null, null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(squatter.HasPassword, Is.False);
            Assert.That(squatter.EmailVerified, Is.True);
            Assert.That(squatterSession.IsRevoked, Is.True);
            Assert.That(_startedSession!.UserId, Is.EqualTo(squatter.Id));
        });
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task GetAuthorizationRequest_OffersPasswordSignInUnlessSwitchedOff(bool switchedOff, bool expected)
    {
        var id = Guid.NewGuid();
        var requests = new Mock<IAuthorizationRequestReadService>();
        requests.Setup(x => x.GetAsync(id, CancellationToken.None))
            .ReturnsAsync(new AuthorizationRequestReadModel(id, "vaultly-web", Now.AddMinutes(5), null));
        var settings = new Mock<ISignInSettingsReadService>();
        settings.Setup(x => x.GetDisabledMethodsAsync(CancellationToken.None))
            .ReturnsAsync(switchedOff ? new HashSet<string> { "password" } : new HashSet<string>());

        var result = await new GetAuthorizationRequestHandler(
                requests.Object, new ClientRegistry(Options()), [], settings.Object, new FakeCaptcha(), Clock())
            .Handle(new GetAuthorizationRequestQuery(id), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result!.PasswordSignIn, Is.EqualTo(expected));
            Assert.That(result.CaptchaSiteKey, Is.EqualTo(expected ? FakeCaptcha.Key : null));
        });
    }

    private User UserWithPassword()
    {
        var user = User.RegisterWithPassword(new EmailAddress("ada@example.com"), new PersonName("Ada"), Hasher.Hash(new Password(GoodPassword)), Now);
        _users.Setup(x => x.GetByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        return user;
    }

    private void SwitchPasswordOff()
    {
        var settings = SignInSettings.CreateDefault();
        settings.Disable(SignInMethod.Password, [new SignInMethod("google"), SignInMethod.Password]);
        _settings.Setup(x => x.FindAsync(It.IsAny<CancellationToken>())).ReturnsAsync(settings);
    }

    private SignInWithPasswordCommand SignIn(string email, string password, string? deviceToken = null)
        => new(_request.Id.Value, email, password, "unit-test", "127.0.0.1", deviceToken);

    private async Task FailFromAddress(int times, string? deviceToken = null)
    {
        for (var attempt = 0; attempt < times; attempt++)
        {
            try
            {
                await CreateSignInHandler().Handle(SignIn("ada@example.com", "wrong password here", deviceToken), CancellationToken.None);
            }
            catch (PasswordSignInException)
            {
            }
        }
    }

    private RegisterWithPasswordCommand Register(string name, string email) => new(_request.Id.Value, name, email, GoodPassword, "captcha-token", null, "203.0.113.7");

    private SignInWithPasswordHandler CreateSignInHandler()
        => new(_requests.Object, _users.Object, _devices, _throttles, _settings.Object, _unitOfWork.Object, Hasher,
            TokenHasher(), Gate(), Clock(), Logger());

    private RegisterWithPasswordHandler CreateRegisterHandler()
        => new(_requests.Object, _users.Object, _settings.Object, _unitOfWork.Object, _captcha, Hasher, Gate(), Clock(), Logger());

    private SignInGate Gate()
        => SignInTestKit.Gate(_sessions.Object, _tokenGenerator.Object, TokenHasher(), Options(), _devices, _challenges);

    private static IOptions<IdentityOptions> Options()
        => Microsoft.Extensions.Options.Options.Create(new IdentityOptions { AuthCodeTtlMinutes = 2, SsoSessionTtlHours = 12 });

    private static TimeProvider Clock() => new FixedTime(Now);

    private static ILogger Logger() => new LoggerConfiguration().CreateLogger();

    private static ITokenHasher TokenHasher()
    {
        var hasher = new Mock<ITokenHasher>();
        hasher.Setup(x => x.HashToken(It.IsAny<string>())).Returns<string>(value => $"hash:{value}");
        return hasher.Object;
    }
}
