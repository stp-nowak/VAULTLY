using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Application.Features.Passwords.RegisterWithPassword;

public sealed class RegisterWithPasswordHandler(
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    ISignInSettingsRepository signInSettingsRepository,
    IUnitOfWork unitOfWork,
    ICaptchaVerifier captchaVerifier,
    IPasswordHasher passwordHasher,
    SignInGate signInGate,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<RegisterWithPasswordCommand, AuthCallbackResult>
{
    private readonly IAuthorizationRequestRepository _authorizationRequestRepository = authorizationRequestRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ISignInSettingsRepository _signInSettingsRepository = signInSettingsRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly ICaptchaVerifier _captchaVerifier = captchaVerifier;
    private readonly IPasswordHasher _passwordHasher = passwordHasher;
    private readonly SignInGate _signInGate = signInGate;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<RegisterWithPasswordHandler>();

    public async Task<AuthCallbackResult> Handle(RegisterWithPasswordCommand request, CancellationToken cancellationToken)
    {
        await SignInMethodGuard.EnsurePasswordUsableAsync(_signInSettingsRepository, cancellationToken);
        if (!await _captchaVerifier.VerifyAsync(request.CaptchaToken, request.IpAddress, cancellationToken))
        {
            throw PasswordSignInException.CaptchaNotSolved();
        }

        var now = _clock.GetUtcNow();
        var authorizationRequest = await _authorizationRequestRepository.GetByIdAsync(
            AuthorizationRequestId.From(request.AuthorizationRequestId),
            cancellationToken) ?? throw new AuthorizationRequestNotFoundException();
        authorizationRequest.EnsurePending(now);

        var email = new EmailAddress(request.Email);
        var name = new PersonName(request.Name);
        var password = new Password(request.Password);

        if (await _userRepository.GetByEmailAsync(email, cancellationToken) is not null)
        {
            throw PasswordSignInException.EmailAlreadyUsed();
        }

        var user = User.RegisterWithPassword(email, name, _passwordHasher.Hash(password), now);
        _userRepository.Add(user);

        var result = _signInGate.Complete(
            user.Id,
            authorizationRequest,
            new AuthMethod(SignInMethod.Password.Value),
            new SignInContext(request.UserAgent, request.IpAddress, request.DeviceToken),
            knownDevice: null,
            DeviceHandling.Remember,
            secondFactorVerified: false,
            now);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.Information("Registered user {UserId} with a password, client {ClientId}", user.Id.Value, authorizationRequest.ClientId.Value);

        return result;
    }
}
