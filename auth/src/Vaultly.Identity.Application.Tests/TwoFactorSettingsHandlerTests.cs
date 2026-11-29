using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Serilog;

using Vaultly.Core;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Features.TwoFactorSettings;
using Vaultly.Identity.Application.Features.TwoFactorSettings.ChooseDefaultTwoFactorMethod;
using Vaultly.Identity.Application.Features.TwoFactorSettings.ConfirmTwoFactorSetup;
using Vaultly.Identity.Application.Features.TwoFactorSettings.DisableTwoFactorMethod;
using Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;
using Vaultly.Identity.Application.Features.TwoFactorSettings.ReplaceRecoveryCodes;
using Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorConfirmation;
using Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorSetup;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Application.TwoFactor.Email;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;
using Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;
using Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class TwoFactorSettingsHandlerTests
{
    private const string EmailCode = "123456";
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid SessionId = Guid.NewGuid();

    private Mock<IUserRepository> _users = null!;
    private Mock<IUnitOfWork> _unitOfWork = null!;
    private InMemoryTwoFactorSetups _setups = null!;
    private InMemoryTwoFactorConfirmations _confirmations = null!;
    private InMemoryKnownDevices _devices = null!;
    private List<EmailMessage> _emails = null!;
    private int _recoveryCodesIssued;
    private User _user = null!;

    [SetUp]
    public void SetUp()
    {
        _users = new Mock<IUserRepository>();
        _unitOfWork = new Mock<IUnitOfWork>();
        _setups = new InMemoryTwoFactorSetups();
        _confirmations = new InMemoryTwoFactorConfirmations();
        _devices = new InMemoryKnownDevices();
        _emails = [];
        _recoveryCodesIssued = 0;
        _user = User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now);
        _users.Setup(x => x.GetByIdAsync(_user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() => _user);
    }

    [Test]
    public async Task GetStatus_ListsEveryMethodAndTheMethodTheCodesBackUp()
    {
        var readService = new Mock<ITwoFactorStatusReadService>();
        readService.Setup(x => x.GetAsync(_user.Id.Value, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserTwoFactorSummary([TwoFactorMethod.Authenticator], TwoFactorMethod.Authenticator, 8));

        var status = await new GetTwoFactorStatusHandler(readService.Object, Methods())
            .Handle(new GetTwoFactorStatusQuery(_user.Id.Value), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(status.AvailableMethods, Is.EqualTo(new[] { TwoFactorMethod.Authenticator, TwoFactorMethod.Email }));
            Assert.That(status.EnabledMethods, Is.EqualTo(new[] { TwoFactorMethod.Authenticator }));
            Assert.That(status.DefaultMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.That(status.RecoveryCodesLeft, Is.EqualTo(8));
            Assert.That(status.RecoveryCodesMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
        });
    }

    [Test]
    public async Task GetStatus_WithOnlyEmail_HasNoRecoveryCodesMethod()
    {
        var readService = new Mock<ITwoFactorStatusReadService>();
        readService.Setup(x => x.GetAsync(_user.Id.Value, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserTwoFactorSummary([TwoFactorMethod.Email], TwoFactorMethod.Email, 0));

        var status = await new GetTwoFactorStatusHandler(readService.Object, Methods())
            .Handle(new GetTwoFactorStatusQuery(_user.Id.Value), CancellationToken.None);

        Assert.That(status.RecoveryCodesMethod, Is.Null);
    }

    [Test]
    public async Task StartSetup_ShowsTheNewKeyAndTheSameSetupWhenOpenedAgain()
    {
        var first = await StartSetup(TwoFactorMethod.Authenticator);
        var again = await StartSetup(TwoFactorMethod.Authenticator);

        Assert.Multiple(() =>
        {
            Assert.That(first.Prompt, Is.EqualTo(TwoFactorPrompt.ScanQrCode("otpauth://totp/ada@example.com", FakeAppProvider.SetupKey)));
            Assert.That(first.ResendAvailableAt, Is.Null);
            Assert.That(again.Prompt, Is.EqualTo(first.Prompt));
            Assert.That(_setups.Items, Has.Count.EqualTo(1));
            Assert.That(_user.HasTwoFactor, Is.False);
        });
    }

    [Test]
    public async Task StartSetup_OfEmail_SendsOneCodeUntilAskedToRestart()
    {
        var first = await StartSetup(TwoFactorMethod.Email);
        await StartSetup(TwoFactorMethod.Email);

        Assert.Multiple(() =>
        {
            Assert.That(first.Prompt, Is.EqualTo(TwoFactorPrompt.CodeSentTo("a***@example.com")));
            Assert.That(first.ResendAvailableAt, Is.EqualTo(Now + EmailCodeProvider.ResendInterval));
            Assert.That(_emails, Has.Count.EqualTo(1));
            Assert.That(_emails[0].TextBody, Does.Contain(EmailCode));
        });
    }

    [Test]
    public async Task StartSetup_RestartBeforeTheResendTime_SendsNothing()
    {
        await StartSetup(TwoFactorMethod.Email);

        Assert.ThrowsAsync<TwoFactorResendTooSoonException>(() => StartSetup(TwoFactorMethod.Email, restart: true, now: Now.AddSeconds(30)));
        Assert.That(_emails, Has.Count.EqualTo(1));
    }

    [Test]
    public void StartSetup_OfAMethodAlreadyOn_Throws()
    {
        _user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);

        Assert.ThrowsAsync<TwoFactorMethodAlreadyEnabledException>(() => StartSetup(TwoFactorMethod.Email));
    }

    [Test]
    public async Task ConfirmSetup_TurnsTheAppOnAndHandsOutTenRecoveryCodesOnce()
    {
        await StartSetup(TwoFactorMethod.Authenticator);

        var confirmed = await ConfirmSetup(TwoFactorMethod.Authenticator, FakeAppProvider.Code);

        Assert.Multiple(() =>
        {
            Assert.That(_user.EnabledTwoFactorMethods, Is.EqualTo(new[] { TwoFactorMethod.Authenticator }));
            Assert.That(_user.DefaultTwoFactorMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.That(_user.GetTwoFactorCredential(TwoFactorMethod.Authenticator).State, Is.EqualTo(new ProtectedState("app-setup:confirmed")));
            Assert.That(confirmed.RecoveryCodes, Has.Count.EqualTo(10).And.Unique);
            Assert.That(_user.UnusedRecoveryCodes, Is.EqualTo(10));
            Assert.That(_user.RecoveryCodes.Select(x => x.Hash.Value), Does.Not.Contain(confirmed.RecoveryCodes![0]));
            Assert.That(_setups.Items.Single().IsPending(Now), Is.False);
            Assert.That(_emails.Single().Subject, Is.EqualTo("Your Vaultly two-step verification changed"));
        });
    }

    [Test]
    public async Task ConfirmSetup_WhenTheUserStillHasCodes_HandsOutNoNewOnes()
    {
        _user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        _user.ReplaceRecoveryCodes([new TokenHash("hash:OLD")]);
        await StartSetup(TwoFactorMethod.Authenticator);

        var confirmed = await ConfirmSetup(TwoFactorMethod.Authenticator, FakeAppProvider.Code);

        Assert.That(confirmed.RecoveryCodes, Is.Null);
    }

    [Test]
    public async Task ConfirmSetup_OfEmail_HandsOutNoCodes()
    {
        await StartSetup(TwoFactorMethod.Email);

        var confirmed = await ConfirmSetup(TwoFactorMethod.Email, EmailCode);

        Assert.Multiple(() =>
        {
            Assert.That(confirmed.RecoveryCodes, Is.Null);
            Assert.That(_user.EnabledTwoFactorMethods, Is.EqualTo(new[] { TwoFactorMethod.Email }));
        });
    }

    [Test]
    public async Task ConfirmSetup_WithAWrongCode_CountsItAndKeepsTheMethodOff()
    {
        await StartSetup(TwoFactorMethod.Authenticator);

        Assert.ThrowsAsync<TwoFactorCodeRejectedException>(() => ConfirmSetup(TwoFactorMethod.Authenticator, "000000"));
        Assert.Multiple(() =>
        {
            Assert.That(_setups.Items.Single().FailedAttempts, Is.EqualTo(1));
            Assert.That(_user.HasTwoFactor, Is.False);
            _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        });
    }

    [Test]
    public void ConfirmSetup_WithoutASetup_Throws()
        => Assert.ThrowsAsync<TwoFactorSetupExpiredException>(() => ConfirmSetup(TwoFactorMethod.Authenticator, FakeAppProvider.Code));

    [Test]
    public async Task ChooseDefault_PicksAnotherOfTheUsersMethods()
    {
        EnableBoth();

        await new ChooseDefaultTwoFactorMethodHandler(_users.Object, _unitOfWork.Object)
            .Handle(new ChooseDefaultTwoFactorMethodCommand(_user.Id.Value, TwoFactorMethod.Email), CancellationToken.None);

        Assert.That(_user.DefaultTwoFactorMethod, Is.EqualTo(TwoFactorMethod.Email));
    }

    [Test]
    public async Task StartConfirmation_StartsTheDefaultMethodAndResumesIt()
    {
        EnableBoth();

        var first = await StartConfirmation();
        var again = await StartConfirmation();

        Assert.Multiple(() =>
        {
            Assert.That(first.ActiveMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
            Assert.That(first.Methods, Is.EqualTo(new[] { TwoFactorMethod.Authenticator, TwoFactorMethod.Email }));
            Assert.That(first.Prompt, Is.EqualTo(TwoFactorPrompt.EnterGeneratedCode));
            Assert.That(first.RecoveryCodes, Is.True);
            Assert.That(again.ActiveMethod, Is.EqualTo(first.ActiveMethod));
            Assert.That(_confirmations.Items, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task StartConfirmation_SwitchingToEmail_SendsACode()
    {
        EnableBoth();
        await StartConfirmation();

        var switched = await StartConfirmation(TwoFactorMethod.Email);

        Assert.Multiple(() =>
        {
            Assert.That(switched.ActiveMethod, Is.EqualTo(TwoFactorMethod.Email));
            Assert.That(switched.Prompt, Is.EqualTo(TwoFactorPrompt.CodeSentTo("a***@example.com")));
            Assert.That(_emails, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void StartConfirmation_WithoutTwoStepVerification_Throws()
        => Assert.ThrowsAsync<TwoFactorNotEnabledException>(() => StartConfirmation());

    [Test]
    public async Task Disable_WithTheCode_TurnsTheMethodOffAndForgetsTrustedBrowsers()
    {
        EnableBoth();
        var device = KnownDevice.Register(_user.Id, new TokenHash("hash:device"), Now);
        device.TrustForTwoFactor(Now.AddDays(30));
        _devices.Add(device);
        await StartConfirmation();

        await Disable(TwoFactorMethod.Email, new AccountChangeCode(FakeAppProvider.Code, IsRecoveryCode: false));

        Assert.Multiple(() =>
        {
            Assert.That(_user.EnabledTwoFactorMethods, Is.EqualTo(new[] { TwoFactorMethod.Authenticator }));
            Assert.That(device.IsTrustedForTwoFactor(Now), Is.False);
            Assert.That(_confirmations.Items.Single().IsPending(Now), Is.False);
            Assert.That(_emails.Single().TextBody, Does.Contain("turned off"));
        });
    }

    [Test]
    public async Task Disable_WithARecoveryCode_UsesItUp()
    {
        EnableBoth();
        await StartConfirmation();

        await Disable(TwoFactorMethod.Authenticator, new AccountChangeCode("abcde-23456", IsRecoveryCode: true));

        Assert.Multiple(() =>
        {
            Assert.That(_user.EnabledTwoFactorMethods, Is.EqualTo(new[] { TwoFactorMethod.Email }));
            Assert.That(_user.UnusedRecoveryCodes, Is.Zero);
        });
    }

    [Test]
    public async Task Disable_TheLastMethodThatGivesCodes_DiscardsTheCodes()
    {
        EnableBoth();
        await StartConfirmation();

        await Disable(TwoFactorMethod.Authenticator, new AccountChangeCode(FakeAppProvider.Code, false));

        Assert.Multiple(() =>
        {
            Assert.That(_user.EnabledTwoFactorMethods, Is.EqualTo(new[] { TwoFactorMethod.Email }));
            Assert.That(_user.RecoveryCodes, Is.Empty);
        });
    }

    [Test]
    public async Task Disable_AMethodThatGivesNoCodes_KeepsTheCodes()
    {
        EnableBoth();
        await StartConfirmation();

        await Disable(TwoFactorMethod.Email, new AccountChangeCode(FakeAppProvider.Code, false));

        Assert.That(_user.UnusedRecoveryCodes, Is.EqualTo(1));
    }

    [Test]
    public async Task Disable_WithAWrongCode_CountsItAndKeepsTheMethod()
    {
        EnableBoth();
        await StartConfirmation();

        Assert.ThrowsAsync<TwoFactorCodeRejectedException>(() => Disable(TwoFactorMethod.Email, new AccountChangeCode("000000", false)));
        Assert.Multiple(() =>
        {
            Assert.That(_confirmations.Items.Single().FailedAttempts, Is.EqualTo(1));
            Assert.That(_user.EnabledTwoFactorMethods, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void Disable_WithoutAConfirmation_Throws()
    {
        EnableBoth();

        Assert.ThrowsAsync<TwoFactorConfirmationExpiredException>(() => Disable(TwoFactorMethod.Email, new AccountChangeCode(FakeAppProvider.Code, false)));
    }

    [Test]
    public async Task Disable_ReusingAUsedConfirmation_Throws()
    {
        EnableBoth();
        await StartConfirmation();
        await Disable(TwoFactorMethod.Email, new AccountChangeCode(FakeAppProvider.Code, false));
        _user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);

        Assert.ThrowsAsync<TwoFactorConfirmationExpiredException>(() => Disable(TwoFactorMethod.Email, new AccountChangeCode(FakeAppProvider.Code, false)));
    }

    [Test]
    public async Task AfterTooManyWrongCodes_NoNewConfirmationStartsUntilItExpires()
    {
        EnableBoth();
        await StartConfirmation();
        for (var i = 0; i < 5; i++)
        {
            Assert.ThrowsAsync<TwoFactorCodeRejectedException>(() => Disable(TwoFactorMethod.Email, new AccountChangeCode("000000", false)));
        }

        Assert.ThrowsAsync<TwoFactorConfirmationLockedException>(() => StartConfirmation(now: Now.AddMinutes(5)));
        Assert.That((await StartConfirmation(now: Now.AddMinutes(10))).ActiveMethod, Is.EqualTo(TwoFactorMethod.Authenticator));
    }

    [Test]
    public async Task ReplaceRecoveryCodes_HandsOutNewCodesAndRetiresTheOldOnes()
    {
        EnableBoth();
        await StartConfirmation();

        var codes = await ReplaceCodes(new AccountChangeCode(FakeAppProvider.Code, false));

        Assert.Multiple(() =>
        {
            Assert.That(codes, Has.Count.EqualTo(10));
            Assert.That(_user.UnusedRecoveryCodes, Is.EqualTo(10));
            Assert.That(_user.RedeemRecoveryCode(new TokenHash("hash:ABCDE23456"), Now), Is.False);
            Assert.That(_user.RedeemRecoveryCode(new TokenHash($"hash:{OneTimeCodes.Normalize(codes[0])}"), Now), Is.True);
        });
    }

    [Test]
    public async Task ReplaceRecoveryCodes_WithoutAMethodThatGivesCodes_Throws()
    {
        _user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        await StartConfirmation();

        Assert.ThrowsAsync<TwoFactorNotEnabledException>(() => ReplaceCodes(new AccountChangeCode(EmailCode, false)));
        Assert.That(_user.RecoveryCodes, Is.Empty);
    }

    private Task<IReadOnlyList<string>> ReplaceCodes(AccountChangeCode code)
        => new ReplaceRecoveryCodesHandler(
                _users.Object, _confirmations, _unitOfWork.Object, Methods(), CodeGenerator(), TokenHasher(), EmailQueue(), new FixedTime(Now), Logger())
            .Handle(new ReplaceRecoveryCodesCommand(_user.Id.Value, SessionId, code), CancellationToken.None);

    private void EnableBoth()
    {
        _user.EnableTwoFactor(TwoFactorMethod.Authenticator, new ProtectedState("app-secret"), Now);
        _user.EnableTwoFactor(TwoFactorMethod.Email, null, Now);
        _user.ReplaceRecoveryCodes([new TokenHash("hash:ABCDE23456")]);
    }

    private Task<TwoFactorSetupDto> StartSetup(TwoFactorMethod method, bool restart = false, DateTimeOffset? now = null)
        => new StartTwoFactorSetupHandler(_users.Object, _setups, _unitOfWork.Object, Methods(), Options(), new FixedTime(now ?? Now))
            .Handle(new StartTwoFactorSetupCommand(_user.Id.Value, method, restart), CancellationToken.None);

    private Task<ConfirmedTwoFactorSetupDto> ConfirmSetup(TwoFactorMethod method, string code)
        => new ConfirmTwoFactorSetupHandler(
                _users.Object, _setups, _unitOfWork.Object, Methods(), CodeGenerator(), TokenHasher(), EmailQueue(), new FixedTime(Now), Logger())
            .Handle(new ConfirmTwoFactorSetupCommand(_user.Id.Value, method, code), CancellationToken.None);

    private Task<TwoFactorConfirmationDto> StartConfirmation(TwoFactorMethod? method = null, DateTimeOffset? now = null)
        => new StartTwoFactorConfirmationHandler(_users.Object, _confirmations, _unitOfWork.Object, Methods(), Options(), new FixedTime(now ?? Now))
            .Handle(new StartTwoFactorConfirmationCommand(_user.Id.Value, SessionId, method, Resend: false), CancellationToken.None);

    private Task Disable(TwoFactorMethod method, AccountChangeCode code)
        => new DisableTwoFactorMethodHandler(
                _users.Object, _confirmations, _devices, _unitOfWork.Object, Methods(), TokenHasher(), EmailQueue(), new FixedTime(Now), Logger())
            .Handle(new DisableTwoFactorMethodCommand(_user.Id.Value, SessionId, method, code), CancellationToken.None);

    private TwoFactorMethods Methods()
        => new([new FakeAppProvider(), new EmailCodeProvider(EmailQueue(), CodeGenerator(), new PlainSecretProtector(), Options())]);

    private IEmailQueue EmailQueue()
    {
        var emailQueue = new Mock<IEmailQueue>();
        emailQueue.Setup(x => x.Enqueue(It.IsAny<EmailMessage>())).Callback<EmailMessage>(_emails.Add);
        return emailQueue.Object;
    }

    private IOneTimeCodeGenerator CodeGenerator()
    {
        var codes = new Mock<IOneTimeCodeGenerator>();
        codes.Setup(x => x.GenerateDigits(EmailCodeProvider.CodeLength)).Returns(EmailCode);
        codes.Setup(x => x.GenerateRecoveryCode()).Returns(() => $"CODE{++_recoveryCodesIssued:00}-XXXXX");
        return codes.Object;
    }

    private static IOptions<IdentityOptions> Options() => Microsoft.Extensions.Options.Options.Create(new IdentityOptions());

    private static ILogger Logger() => new LoggerConfiguration().CreateLogger();

    private static ITokenHasher TokenHasher()
    {
        var hasher = new Mock<ITokenHasher>();
        hasher.Setup(x => x.HashToken(It.IsAny<string>())).Returns<string>(value => $"hash:{value}");
        return hasher.Object;
    }
}
