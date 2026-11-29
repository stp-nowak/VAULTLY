using Moq;

using NUnit.Framework;

using Serilog;

using Vaultly.Core;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Features.Passwords.CancelPasswordReset;
using Vaultly.Identity.Application.Features.Passwords.RequestPasswordReset;
using Vaultly.Identity.Application.Features.Passwords.ResetPassword;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.PasswordResets;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.ExternalIdentities;
using Vaultly.Identity.Domain.Users.Passwords;
using Vaultly.Identity.Infrastructure.Security;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class PasswordResetHandlerTests
{
    private const string Token = "reset-token";
    private const string NewPassword = "correct horse battery staple";

    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly IdentityPasswordHasher Hasher = new();
    private static readonly TokenHash HashOfToken = new($"hash:{Token}");

    private Mock<IUserRepository> _users = null!;
    private Mock<IPasswordResetRepository> _resets = null!;
    private Mock<ISessionRepository> _sessions = null!;
    private Mock<ISignInSettingsRepository> _settings = null!;
    private Mock<IUnitOfWork> _unitOfWork = null!;
    private Mock<ITokenGenerator> _tokenGenerator = null!;
    private List<EmailMessage> _sent = null!;
    private List<PasswordReset> _added = null!;
    private InMemorySignInThrottles _throttles = null!;
    private InMemoryKnownDevices _devices = null!;

    [SetUp]
    public void SetUp()
    {
        _users = new Mock<IUserRepository>();
        _resets = new Mock<IPasswordResetRepository>();
        _added = [];
        _resets.Setup(x => x.Add(It.IsAny<PasswordReset>())).Callback<PasswordReset>(_added.Add);
        _sessions = new Mock<ISessionRepository>();
        _sessions.Setup(x => x.GetActiveForUserAsync(It.IsAny<UserId>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _settings = new Mock<ISignInSettingsRepository>();
        _unitOfWork = new Mock<IUnitOfWork>();
        _tokenGenerator = new Mock<ITokenGenerator>();
        _tokenGenerator.Setup(x => x.GenerateToken(32)).Returns(Token);
        _sent = [];
        _throttles = new InMemorySignInThrottles();
        _devices = new InMemoryKnownDevices();
    }

    [Test]
    public async Task Request_ForAnUnknownEmail_SendsNothing()
    {
        await CreateRequestHandler().Handle(new RequestPasswordResetCommand("nobody@example.com", null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_sent, Is.Empty);
            Assert.That(_added, Is.Empty);
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Request_ForAnAccount_StoresOnlyTheHashAndEmailsTheLinks()
    {
        var user = KnownUser(UserWithPassword());
        var requestId = Guid.NewGuid();

        await CreateRequestHandler().Handle(new RequestPasswordResetCommand("ADA@example.com", requestId), CancellationToken.None);

        var reset = _added.Single();
        var mail = _sent.Single();
        Assert.Multiple(() =>
        {
            Assert.That(reset.UserId, Is.EqualTo(user.Id));
            Assert.That(reset.TokenHash, Is.EqualTo(HashOfToken));
            Assert.That(reset.ExpiresAt, Is.EqualTo(Now.AddMinutes(30)));
            Assert.That(mail.To, Is.EqualTo(user.Email));
            Assert.That(mail.TextBody, Does.Contain($"https://login.test/reset-password?token={Token}&request={requestId}"));
            Assert.That(mail.TextBody, Does.Contain($"https://login.test/cancel-password-reset?token={Token}"));
            Assert.That(mail.HtmlBody, Does.Contain($"https://login.test/cancel-password-reset?token={Token}"));
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Request_ForAnAccountWithoutPassword_EmailsALinkToo()
    {
        KnownUser(User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now));

        await CreateRequestHandler().Handle(new RequestPasswordResetCommand("ada@example.com", null), CancellationToken.None);

        Assert.That(_sent.Single().TextBody, Does.Contain($"reset-password?token={Token}"));
    }

    [Test]
    public async Task Request_AfterTheResendInterval_CancelsTheEarlierLink()
    {
        var user = KnownUser(UserWithPassword());
        var earlier = PasswordReset.Issue(user.Id, new TokenHash("hash:earlier"), Now - PasswordReset.ResendInterval, Now.AddMinutes(29));
        _resets.Setup(x => x.GetLatestForUserAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(earlier);

        await CreateRequestHandler().Handle(new RequestPasswordResetCommand("ada@example.com", null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(earlier.IsPending(Now), Is.False);
            Assert.That(_added, Has.Exactly(1).Items);
            Assert.That(_sent, Has.Exactly(1).Items);
        });
    }

    [Test]
    public async Task Request_WithinTheResendInterval_SendsNoSecondMail()
    {
        var user = KnownUser(UserWithPassword());
        var earlier = PasswordReset.Issue(user.Id, new TokenHash("hash:earlier"), Now.AddSeconds(-10), Now.AddMinutes(30));
        _resets.Setup(x => x.GetLatestForUserAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(earlier);

        await CreateRequestHandler().Handle(new RequestPasswordResetCommand("ada@example.com", null), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_sent, Is.Empty);
            Assert.That(_added, Is.Empty);
            Assert.That(earlier.IsPending(Now), Is.True);
        });
    }

    [Test]
    public void Request_WithAMalformedEmail_IsRefusedAsInvalidInput()
        => Assert.ThrowsAsync<InvalidValueException>(() => CreateRequestHandler().Handle(
            new RequestPasswordResetCommand("not-an-email", null), CancellationToken.None));

    [Test]
    public void Request_WhilePasswordSignInIsSwitchedOff_IsRefused()
    {
        SwitchPasswordOff();

        Assert.ThrowsAsync<InvalidOperationException>(() => CreateRequestHandler().Handle(
            new RequestPasswordResetCommand("ada@example.com", null), CancellationToken.None));
    }

    [Test]
    public async Task Reset_WithAValidLink_SetsThePasswordUsesTheLinkAndEndsEverySession()
    {
        var user = UserWithPassword();
        var reset = PendingReset(user);
        var session = Session.Create(user.Id, new AuthMethod("password"), null, null, new TokenHash("hash:sso"), Now.AddHours(-1), Now.AddHours(11));
        _sessions.Setup(x => x.GetActiveForUserAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync([session]);

        await CreateResetHandler().Handle(new ResetPasswordCommand(Token, NewPassword), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(Hasher.Verify(user.PasswordHash!, new Password(NewPassword)), Is.Not.EqualTo(PasswordVerification.Failed));
            Assert.That(reset.UsedAt, Is.EqualTo(Now));
            Assert.That(session.IsRevoked, Is.True);
        });
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Reset_OfAnAccountWithoutPassword_KeepsItsProviderAndAddsAPassword()
    {
        var user = User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now);
        user.LinkExternalIdentity(new ProviderId("google"), new ProviderUserId("google-1"), user.Email, user.Name, Now);
        PendingReset(user);

        await CreateResetHandler().Handle(new ResetPasswordCommand(Token, NewPassword), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(user.HasPassword, Is.True);
            Assert.That(user.ExternalIdentities, Has.Exactly(1).Items);
        });
    }

    [Test]
    public async Task Reset_ClearsEveryPausedSourceOfTheAccount()
    {
        var user = UserWithPassword();
        PendingReset(user);
        var throttle = SignInThrottle.Start(user.Id, SignInSource.ForAddress("203.0.113.7"));
        for (var attempt = 0; attempt < SignInThrottle.MaxFailures; attempt++)
        {
            throttle.RecordFailure(Now);
        }

        _throttles.Add(throttle);
        _throttles.Add(SignInThrottle.Start(UserId.New(), SignInSource.ForAddress("203.0.113.7")));

        await CreateResetHandler().Handle(new ResetPasswordCommand(Token, NewPassword), CancellationToken.None);

        Assert.That(_throttles.Items.Select(x => x.UserId), Has.None.EqualTo(user.Id).And.Exactly(1).Items);
    }

    [Test]
    public async Task Reset_StopsEveryBrowserOfTheAccountFromSkippingTheTwoFactorStep()
    {
        var user = UserWithPassword();
        PendingReset(user);
        var trusted = KnownDevice.Register(user.Id, new TokenHash("hash:device"), Now);
        trusted.TrustForTwoFactor(Now.AddDays(30));
        var someoneElses = KnownDevice.Register(UserId.New(), new TokenHash("hash:other"), Now);
        someoneElses.TrustForTwoFactor(Now.AddDays(30));
        _devices.Add(trusted);
        _devices.Add(someoneElses);

        await CreateResetHandler().Handle(new ResetPasswordCommand(Token, NewPassword), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(trusted.IsTrustedForTwoFactor(Now), Is.False);
            Assert.That(someoneElses.IsTrustedForTwoFactor(Now), Is.True);
        });
    }

    [TestCase("unknown-token")]
    [TestCase("")]
    public void Reset_WithAnUnknownLink_IsRefused(string token)
    {
        PendingReset(UserWithPassword());

        Assert.ThrowsAsync<PasswordResetLinkInvalidException>(() => CreateResetHandler().Handle(
            new ResetPasswordCommand(token, NewPassword), CancellationToken.None));
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void Reset_WithAWeakPassword_IsRefusedBeforeTheLinkIsUsed()
    {
        var reset = PendingReset(UserWithPassword());

        Assert.ThrowsAsync<WeakPasswordException>(() => CreateResetHandler().Handle(new ResetPasswordCommand(Token, "short"), CancellationToken.None));
        Assert.That(reset.IsPending(Now), Is.True);
    }

    [Test]
    public void Reset_WhilePasswordSignInIsSwitchedOff_IsRefused()
    {
        PendingReset(UserWithPassword());
        SwitchPasswordOff();

        Assert.ThrowsAsync<InvalidOperationException>(() => CreateResetHandler().Handle(
            new ResetPasswordCommand(Token, NewPassword), CancellationToken.None));
    }

    [Test]
    public async Task Cancel_WithAValidLink_MakesTheLinkUnusable()
    {
        var reset = PendingReset(UserWithPassword());

        await CreateCancelHandler().Handle(new CancelPasswordResetCommand(Token), CancellationToken.None);

        Assert.That(reset.CancelledAt, Is.EqualTo(Now));
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.ThrowsAsync<PasswordResetLinkInvalidException>(() => CreateResetHandler().Handle(
            new ResetPasswordCommand(Token, NewPassword), CancellationToken.None));
    }

    [TestCase("unknown-token")]
    [TestCase("")]
    public async Task Cancel_WithAnUnknownLink_DoesNothing(string token)
    {
        var reset = PendingReset(UserWithPassword());

        await CreateCancelHandler().Handle(new CancelPasswordResetCommand(token), CancellationToken.None);

        Assert.That(reset.IsPending(Now), Is.True);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Cancel_OfAUsedLink_DoesNothing()
    {
        var reset = PendingReset(UserWithPassword());
        reset.Redeem(Now);

        await CreateCancelHandler().Handle(new CancelPasswordResetCommand(Token), CancellationToken.None);

        Assert.That(reset.CancelledAt, Is.Null);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private PasswordReset PendingReset(User user)
    {
        var reset = PasswordReset.Issue(user.Id, HashOfToken, Now.AddMinutes(-1), Now.AddMinutes(29));
        _resets.Setup(x => x.GetByTokenHashAsync(HashOfToken, It.IsAny<CancellationToken>())).ReturnsAsync(reset);
        _users.Setup(x => x.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        return reset;
    }

    private static User UserWithPassword()
        => User.RegisterWithPassword(new EmailAddress("ada@example.com"), new PersonName("Ada"), Hasher.Hash(new Password("the old password")), Now);

    private User KnownUser(User user)
    {
        _users.Setup(x => x.GetByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        return user;
    }

    private void SwitchPasswordOff()
    {
        var settings = SignInSettings.CreateDefault();
        settings.Disable(SignInMethod.Password, [new SignInMethod("google"), SignInMethod.Password]);
        _settings.Setup(x => x.FindAsync(It.IsAny<CancellationToken>())).ReturnsAsync(settings);
    }

    private RequestPasswordResetHandler CreateRequestHandler()
        => new(
            _users.Object, _resets.Object, _settings.Object, _unitOfWork.Object, _tokenGenerator.Object, TokenHasher(), EmailQueue(), Clock(),
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions { PublicBaseUrl = "https://identity.test", LoginUiBaseUrl = "https://login.test/" }),
            Logger());

    private ResetPasswordHandler CreateResetHandler()
        => new(_resets.Object, _users.Object, _sessions.Object, _throttles, _devices, _settings.Object, _unitOfWork.Object, Hasher, TokenHasher(), Clock(), Logger());

    private CancelPasswordResetHandler CreateCancelHandler() => new(_resets.Object, _unitOfWork.Object, TokenHasher(), Clock(), Logger());

    private IEmailQueue EmailQueue()
    {
        var queue = new Mock<IEmailQueue>();
        queue.Setup(x => x.Enqueue(It.IsAny<EmailMessage>())).Callback<EmailMessage>(_sent.Add);
        return queue.Object;
    }

    private static TimeProvider Clock() => new FixedTime(Now);

    private static ILogger Logger() => new LoggerConfiguration().CreateLogger();

    private static ITokenHasher TokenHasher()
    {
        var hasher = new Mock<ITokenHasher>();
        hasher.Setup(x => x.HashToken(It.IsAny<string>())).Returns<string>(value => $"hash:{value}");
        return hasher.Object;
    }
}
