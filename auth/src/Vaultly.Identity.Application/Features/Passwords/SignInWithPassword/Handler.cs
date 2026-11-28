using Microsoft.Extensions.Options;

using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Application.Features.Passwords.SignInWithPassword;

public sealed class SignInWithPasswordHandler(
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    ISessionRepository sessionRepository,
    IKnownDeviceRepository knownDeviceRepository,
    ISignInThrottleRepository signInThrottleRepository,
    ISignInSettingsRepository signInSettingsRepository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenGenerator tokenGenerator,
    ITokenHasher tokenHasher,
    TimeProvider clock,
    IOptions<IdentityOptions> identityOptions,
    ILogger logger) : ICommandHandler<SignInWithPasswordCommand, AuthCallbackResult>
{
    private readonly IAuthorizationRequestRepository _authorizationRequestRepository = authorizationRequestRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ISessionRepository _sessionRepository = sessionRepository;
    private readonly IKnownDeviceRepository _knownDeviceRepository = knownDeviceRepository;
    private readonly ISignInThrottleRepository _signInThrottleRepository = signInThrottleRepository;
    private readonly ISignInSettingsRepository _signInSettingsRepository = signInSettingsRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IPasswordHasher _passwordHasher = passwordHasher;
    private readonly ITokenGenerator _tokenGenerator = tokenGenerator;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly TimeProvider _clock = clock;
    private readonly IdentityOptions _identityOptions = identityOptions.Value;
    private readonly ILogger _logger = logger.ForContext<SignInWithPasswordHandler>();

    public async Task<AuthCallbackResult> Handle(SignInWithPasswordCommand request, CancellationToken cancellationToken)
    {
        await SignInMethodGuard.EnsurePasswordUsableAsync(_signInSettingsRepository, cancellationToken);

        var now = _clock.GetUtcNow();
        var authorizationRequest = await _authorizationRequestRepository.GetByIdAsync(
            AuthorizationRequestId.From(request.AuthorizationRequestId),
            cancellationToken) ?? throw new AuthorizationRequestNotFoundException();
        authorizationRequest.EnsurePending(now);

        var password = ParseCredentials(request, out var email);
        var (user, knownDevice) = await VerifyPasswordAsync(email, password, request, now, cancellationToken);

        var started = SsoSessions.Start(
            user.Id, new AuthMethod(SignInMethod.Password.Value), request.UserAgent, request.IpAddress, _tokenGenerator, _tokenHasher, _identityOptions, now);
        _sessionRepository.Add(started.Session);
        var redirectUrl = SignInCompletion.Complete(authorizationRequest, started.Session, _tokenGenerator, _tokenHasher, _identityOptions, now);
        var deviceToken = DeviceRecognition.Remember(
            _knownDeviceRepository, _tokenGenerator, _tokenHasher, user.Id, knownDevice, request.DeviceToken, now);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.Information(
            "Signed in user {UserId} with a password, session {SessionId}, client {ClientId}",
            user.Id.Value,
            started.Session.Id.Value,
            authorizationRequest.ClientId.Value);

        return new AuthCallbackResult(redirectUrl, started.SsoToken, started.ExpiresAt, deviceToken);
    }

    // Malformed input is just a wrong password: it must not reveal anything the other failures do not.
    private static Password ParseCredentials(SignInWithPasswordCommand request, out EmailAddress email)
    {
        try
        {
            email = new EmailAddress(request.Email);
            return new Password(request.Password);
        }
        catch (Exception ex) when (ex is InvalidValueException or WeakPasswordException)
        {
            throw PasswordSignInException.WrongCredentials();
        }
    }

    // Wrong passwords pause only the source they come from (a known device, or else the client address), so nobody
    // can lock the owner out of a browser they have signed in from before.
    private async Task<(User User, KnownDevice? KnownDevice)> VerifyPasswordAsync(
        EmailAddress email,
        Password password,
        SignInWithPasswordCommand request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByEmailAsync(email, cancellationToken);
        if (user?.PasswordHash is not { } hash)
        {
            _passwordHasher.VerifyWithoutAccount(password);
            throw PasswordSignInException.WrongCredentials();
        }

        var knownDevice = await DeviceRecognition.FindAsync(_knownDeviceRepository, _tokenHasher, user.Id, request.DeviceToken, cancellationToken);
        var source = knownDevice is null ? SignInSource.ForAddress(request.IpAddress) : SignInSource.ForDevice(knownDevice.Id);
        var throttle = await _signInThrottleRepository.GetAsync(user.Id, source, cancellationToken);
        if (throttle is not null && throttle.IsLockedOut(now))
        {
            _passwordHasher.VerifyWithoutAccount(password);
            throw PasswordSignInException.WrongCredentials();
        }

        var verification = _passwordHasher.Verify(hash, password);
        if (verification == PasswordVerification.Failed)
        {
            await RecordFailureAsync(user, source, throttle, now, cancellationToken);
            throw PasswordSignInException.WrongCredentials();
        }

        if (verification == PasswordVerification.SucceededRehashNeeded)
        {
            user.UpgradePasswordHash(_passwordHasher.Hash(password));
        }

        if (throttle is not null)
        {
            _signInThrottleRepository.Remove(throttle);
        }

        return (user, knownDevice);
    }

    private async Task RecordFailureAsync(
        User user,
        SignInSource source,
        SignInThrottle? throttle,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (throttle is null)
        {
            throttle = SignInThrottle.Start(user.Id, source);
            _signInThrottleRepository.Add(throttle);
        }

        throttle.RecordFailure(now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.Warning("Wrong password for user {UserId} from a {SignInSourceKind}", user.Id.Value, source.Kind);
    }
}
