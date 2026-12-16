using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Serilog;

using Vaultly.Core;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Features.Registrations.CompleteRegistration;
using Vaultly.Identity.Application.Features.Registrations.StartRegistration;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.AuthorizationRequests.Clients;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.Passwords;
using Vaultly.Identity.Infrastructure.Security;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class RegistrationHandlerTests
{
    private const string Token = "registration-token";
    private const string Callback = "https://app.test/api/auth/callback";
    private const string Challenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";
    private const string GoodPassword = "correct horse battery staple";

    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly IdentityPasswordHasher Hasher = new();
    private static readonly TokenHash HashOfToken = new($"hash:{Token}");

    private Mock<IAuthorizationRequestRepository> _requests = null!;
    private Mock<IUserRepository> _users = null!;
    private Mock<IRegistrationRepository> _registrations = null!;
    private Mock<ISessionRepository> _sessions = null!;
    private Mock<ISignInSettingsRepository> _settings = null!;
    private Mock<IUnitOfWork> _unitOfWork = null!;
    private Mock<ITokenGenerator> _tokenGenerator = null!;
    private InMemoryKnownDevices _devices = null!;
    private FakeCaptcha _captcha = null!;
    private AuthorizationRequest _request = null!;
    private List<Registration> _added = null!;
    private List<User> _createdUsers = null!;
    private List<EmailMessage> _sent = null!;
    private Session? _startedSession;

    [SetUp]
    public void SetUp()
    {
        _request = AuthorizationRequest.Create(
            new ClientId("vaultly-web"), new RedirectUri(Callback), new ClientState("client-state"), new CodeChallenge(Challenge), Now, Now.AddMinutes(10));
        _requests = new Mock<IAuthorizationRequestRepository>();
        _requests.Setup(x => x.GetByIdAsync(_request.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_request);
        _users = new Mock<IUserRepository>();
        _createdUsers = [];
        _users.Setup(x => x.Add(It.IsAny<User>())).Callback<User>(_createdUsers.Add);
        _registrations = new Mock<IRegistrationRepository>();
        _added = [];
        _registrations.Setup(x => x.Add(It.IsAny<Registration>())).Callback<Registration>(_added.Add);
        _sessions = new Mock<ISessionRepository>();
        _startedSession = null;
        _sessions.Setup(x => x.Add(It.IsAny<Session>())).Callback<Session>(x => _startedSession = x);
        _settings = new Mock<ISignInSettingsRepository>();
        _unitOfWork = new Mock<IUnitOfWork>();
        _tokenGenerator = new Mock<ITokenGenerator>();
        _tokenGenerator.Setup(x => x.GenerateToken(32)).Returns(Token);
        _devices = new InMemoryKnownDevices();
        _captcha = new FakeCaptcha();
        _sent = [];
    }

    [Test]
    public async Task Start_ForANewEmail_StoresOnlyTheHashKeepsTheSignInOpenAndEmailsTheLink()
    {
        await CreateStartHandler().Handle(Start(" Ada@Example.com "), CancellationToken.None);

        var registration = _added.Single();
        var mail = _sent.Single();
        Assert.Multiple(() =>
        {
            Assert.That(registration.Email.Value, Is.EqualTo("ada@example.com"));
            Assert.That(registration.TokenHash, Is.EqualTo(HashOfToken));
            Assert.That(registration.AuthorizationRequestId, Is.EqualTo(_request.Id));
            Assert.That(registration.ExpiresAt, Is.EqualTo(Now.AddMinutes(30)));
            Assert.That(_request.ExpiresAt, Is.EqualTo(registration.ExpiresAt));
            Assert.That(mail.To.Value, Is.EqualTo("ada@example.com"));
            Assert.That(mail.TextBody, Does.Contain($"https://login.test/complete-registration?token={Token}"));
            Assert.That(mail.HtmlBody, Does.Contain($"https://login.test/complete-registration?token={Token}"));
            Assert.That(mail.Subject, Does.Not.Contain(Token));
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Start_ForAnEmailWithAnAccount_EmailsHowToSignInInstead()
    {
        var user = User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now);
        _users.Setup(x => x.GetByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await CreateStartHandler().Handle(Start("ada@example.com"), CancellationToken.None);

        var mail = _sent.Single();
        Assert.Multiple(() =>
        {
            Assert.That(mail.To, Is.EqualTo(user.Email));
            Assert.That(mail.TextBody, Does.Contain($"https://login.test/login?request={_request.Id.Value}"));
            Assert.That(mail.TextBody, Does.Contain($"https://login.test/forgot-password?request={_request.Id.Value}"));
            Assert.That(mail.TextBody, Does.Not.Contain(Token));
            Assert.That(_createdUsers, Is.Empty);
        });
    }

    [Test]
    public async Task Start_ChecksTheCaptchaWithTheClientAddress()
    {
        await CreateStartHandler().Handle(Start("ada@example.com"), CancellationToken.None);

        Assert.That(_captcha.Checked, Is.EqualTo(new[] { ("captcha-token", "203.0.113.7") }));
    }

    [Test]
    public void Start_WithAnUnsolvedCaptcha_RefusesBeforeLookingAtTheEmail()
    {
        _captcha = new FakeCaptcha(solved: false);

        var ex = Assert.ThrowsAsync<PasswordSignInException>(() => CreateStartHandler().Handle(Start("ada@example.com"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Failure, Is.EqualTo(PasswordSignInFailure.CaptchaFailed));
            Assert.That(_added, Is.Empty);
            Assert.That(_sent, Is.Empty);
        });
        _users.Verify(x => x.GetByEmailAsync(It.IsAny<EmailAddress>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Start_WithinTheResendInterval_SendsNothing()
    {
        var earlier = Registration.Start(
            new EmailAddress("ada@example.com"), _request.Id, new TokenHash("hash:earlier"), Now.AddSeconds(-30), Now.AddMinutes(29));
        _registrations.Setup(x => x.GetLatestForEmailAsync(earlier.Email, It.IsAny<CancellationToken>())).ReturnsAsync(earlier);

        await CreateStartHandler().Handle(Start("ada@example.com"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_added, Is.Empty);
            Assert.That(_sent, Is.Empty);
            Assert.That(earlier.IsPending(Now), Is.True);
        });
    }

    [Test]
    public async Task Start_AfterTheResendInterval_CancelsTheEarlierLink()
    {
        var earlier = Registration.Start(
            new EmailAddress("ada@example.com"), _request.Id, new TokenHash("hash:earlier"), Now - Registration.ResendInterval, Now.AddMinutes(29));
        _registrations.Setup(x => x.GetLatestForEmailAsync(earlier.Email, It.IsAny<CancellationToken>())).ReturnsAsync(earlier);

        await CreateStartHandler().Handle(Start("ada@example.com"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(earlier.CancelledAt, Is.EqualTo(Now));
            Assert.That(_added, Has.Count.EqualTo(1));
            Assert.That(_sent, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Start_ForAnExpiredSignIn_Throws()
    {
        var expired = AuthorizationRequest.Create(
            new ClientId("vaultly-web"), new RedirectUri(Callback), new ClientState("s"), new CodeChallenge(Challenge), Now.AddMinutes(-20), Now.AddMinutes(-10));
        _requests.Setup(x => x.GetByIdAsync(expired.Id, It.IsAny<CancellationToken>())).ReturnsAsync(expired);

        Assert.ThrowsAsync<AuthorizationRequestExpiredException>(() => CreateStartHandler().Handle(
            new StartRegistrationCommand(expired.Id.Value, "ada@example.com", "captcha-token", null), CancellationToken.None));
        Assert.That(_sent, Is.Empty);
    }

    [Test]
    public void Start_WithPasswordSignInSwitchedOff_Throws()
    {
        SwitchPasswordOff();

        Assert.ThrowsAsync<InvalidOperationException>(() => CreateStartHandler().Handle(Start("ada@example.com"), CancellationToken.None));
        Assert.That(_sent, Is.Empty);
    }

    [Test]
    public void Start_WithAnInvalidEmail_Throws()
        => Assert.ThrowsAsync<InvalidValueException>(() => CreateStartHandler().Handle(Start("not-an-email"), CancellationToken.None));

    [Test]
    public async Task Complete_CreatesAVerifiedUserAndSignsItInToTheSignInItStartedFrom()
    {
        var registration = PendingRegistration();
        _tokenGenerator.SetupSequence(x => x.GenerateToken(32)).Returns("sso-token").Returns("auth-code").Returns("device-token");

        var completed = await CreateCompleteHandler().Handle(Complete(Token), CancellationToken.None);

        var user = _createdUsers.Single();
        Assert.Multiple(() =>
        {
            Assert.That(user.Email, Is.EqualTo(registration.Email));
            Assert.That(user.Name.Value, Is.EqualTo("Ada Lovelace"));
            Assert.That(user.EmailVerified, Is.True);
            Assert.That(Hasher.Verify(user.PasswordHash!, new Password(GoodPassword)), Is.EqualTo(PasswordVerification.Succeeded));
            Assert.That(registration.CompletedAt, Is.EqualTo(Now));
            Assert.That(_startedSession!.UserId, Is.EqualTo(user.Id));
            Assert.That(completed.SignIn!.RedirectUrl, Does.StartWith(Callback));
            Assert.That(completed.SignIn.DeviceToken, Is.EqualTo("device-token"));
            Assert.That(_request.IsCompleted, Is.True);
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Complete_AfterTheSignInEnded_CreatesTheAccountWithoutSigningIn()
    {
        var registration = PendingRegistration();
        _requests.Setup(x => x.GetByIdAsync(registration.AuthorizationRequestId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuthorizationRequest?)null);

        var completed = await CreateCompleteHandler().Handle(Complete(Token), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(completed.SignIn, Is.Null);
            Assert.That(_createdUsers, Has.Count.EqualTo(1));
            Assert.That(_startedSession, Is.Null);
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void Complete_WithAnUnknownLink_Throws()
    {
        Assert.ThrowsAsync<RegistrationLinkInvalidException>(() => CreateCompleteHandler().Handle(Complete("unknown"), CancellationToken.None));
        Assert.That(_createdUsers, Is.Empty);
    }

    [Test]
    public void Complete_WithAUsedLink_Throws()
    {
        PendingRegistration().Complete(Now.AddMinutes(-1));

        Assert.ThrowsAsync<RegistrationLinkInvalidException>(() => CreateCompleteHandler().Handle(Complete(Token), CancellationToken.None));
        Assert.That(_createdUsers, Is.Empty);
    }

    [Test]
    public void Complete_WhenTheEmailGotAnAccountMeanwhile_ThrowsAndKeepsTheLink()
    {
        var registration = PendingRegistration();
        var user = User.Create(registration.Email, new PersonName("Ada"), emailVerified: true, Now);
        _users.Setup(x => x.GetByEmailAsync(registration.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        Assert.ThrowsAsync<RegistrationLinkInvalidException>(() => CreateCompleteHandler().Handle(Complete(Token), CancellationToken.None));
        Assert.Multiple(() =>
        {
            Assert.That(_createdUsers, Is.Empty);
            Assert.That(registration.CompletedAt, Is.Null);
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void Complete_WithAWeakPassword_ThrowsAndKeepsTheLink()
    {
        var registration = PendingRegistration();

        Assert.ThrowsAsync<WeakPasswordException>(() => CreateCompleteHandler().Handle(
            new CompleteRegistrationCommand(Token, "Ada", "short", null, null), CancellationToken.None));
        Assert.That(registration.IsPending(Now), Is.True);
    }

    private Registration PendingRegistration()
    {
        var registration = Registration.Start(new EmailAddress("ada@example.com"), _request.Id, HashOfToken, Now.AddMinutes(-5), Now.AddMinutes(25));
        _registrations.Setup(x => x.GetByTokenHashAsync(HashOfToken, It.IsAny<CancellationToken>())).ReturnsAsync(registration);
        return registration;
    }

    private void SwitchPasswordOff()
    {
        var settings = SignInSettings.CreateDefault();
        settings.Disable(SignInMethod.Password, [new SignInMethod("google"), SignInMethod.Password]);
        _settings.Setup(x => x.FindAsync(It.IsAny<CancellationToken>())).ReturnsAsync(settings);
    }

    private StartRegistrationCommand Start(string email) => new(_request.Id.Value, email, "captcha-token", "203.0.113.7");

    private static CompleteRegistrationCommand Complete(string token) => new(token, "Ada Lovelace", GoodPassword, "Firefox", "203.0.113.7");

    private StartRegistrationHandler CreateStartHandler()
        => new(
            _requests.Object, _users.Object, _registrations.Object, _settings.Object, _unitOfWork.Object, _captcha, _tokenGenerator.Object,
            TokenHasher(), EmailQueue(), Clock(), Options(), Logger());

    private CompleteRegistrationHandler CreateCompleteHandler()
        => new(
            _registrations.Object, _requests.Object, _users.Object, _settings.Object, _unitOfWork.Object, Hasher, TokenHasher(),
            SignInTestKit.Gate(_sessions.Object, _tokenGenerator.Object, TokenHasher(), Options(), _devices), Clock(), Logger());

    private IEmailQueue EmailQueue()
    {
        var queue = new Mock<IEmailQueue>();
        queue.Setup(x => x.Enqueue(It.IsAny<EmailMessage>())).Callback<EmailMessage>(_sent.Add);
        return queue.Object;
    }

    private static IOptions<IdentityOptions> Options()
        => Microsoft.Extensions.Options.Options.Create(new IdentityOptions
        {
            PublicBaseUrl = "https://identity.test",
            LoginUiBaseUrl = "https://login.test/",
            AuthCodeTtlMinutes = 2,
            SsoSessionTtlHours = 12,
        });

    private static TimeProvider Clock() => new FixedTime(Now);

    private static ILogger Logger() => new LoggerConfiguration().CreateLogger();

    private static ITokenHasher TokenHasher()
    {
        var hasher = new Mock<ITokenHasher>();
        hasher.Setup(x => x.HashToken(It.IsAny<string>())).Returns<string>(value => $"hash:{value}");
        return hasher.Object;
    }
}
