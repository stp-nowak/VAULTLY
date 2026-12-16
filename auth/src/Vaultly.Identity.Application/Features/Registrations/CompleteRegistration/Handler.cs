using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Application.Features.Registrations.CompleteRegistration;

public sealed class CompleteRegistrationHandler(
    IRegistrationRepository registrationRepository,
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    ISignInSettingsRepository signInSettingsRepository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenHasher tokenHasher,
    SignInGate signInGate,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<CompleteRegistrationCommand, CompletedRegistration>
{
    private readonly IRegistrationRepository _registrationRepository = registrationRepository;
    private readonly IAuthorizationRequestRepository _authorizationRequestRepository = authorizationRequestRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ISignInSettingsRepository _signInSettingsRepository = signInSettingsRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IPasswordHasher _passwordHasher = passwordHasher;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly SignInGate _signInGate = signInGate;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<CompleteRegistrationHandler>();

    public async Task<CompletedRegistration> Handle(CompleteRegistrationCommand request, CancellationToken cancellationToken)
    {
        await SignInMethodGuard.EnsurePasswordUsableAsync(_signInSettingsRepository, cancellationToken);

        var name = new PersonName(request.Name);
        var password = new Password(request.Password);
        var registration = await FindAsync(request.Token, cancellationToken) ?? throw new RegistrationLinkInvalidException();
        if (await _userRepository.GetByEmailAsync(registration.Email, cancellationToken) is not null)
        {
            throw new RegistrationLinkInvalidException();
        }

        var now = _clock.GetUtcNow();
        registration.Complete(now);
        var user = User.RegisterWithPassword(registration.Email, name, _passwordHasher.Hash(password), now);
        _userRepository.Add(user);

        var authorizationRequest = await _authorizationRequestRepository.GetByIdAsync(registration.AuthorizationRequestId, cancellationToken);
        var signIn = authorizationRequest is { IsCompleted: false } && !authorizationRequest.IsExpired(now)
            ? _signInGate.Complete(
                user.Id,
                authorizationRequest,
                new AuthMethod(SignInMethod.Password.Value),
                new SignInContext(request.UserAgent, request.IpAddress, request.DeviceToken),
                knownDevice: null,
                DeviceHandling.Remember,
                secondFactorVerified: false,
                now)
            : null;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.Information(
            "Registered user {UserId} with a password from registration {RegistrationId}, signed in: {SignedIn}",
            user.Id.Value,
            registration.Id.Value,
            signIn is not null);

        return new CompletedRegistration(signIn);
    }

    private async Task<Registration?> FindAsync(string token, CancellationToken cancellationToken)
        => SubmittedTokens.HashOrNull(token, _tokenHasher) is { } tokenHash
            ? await _registrationRepository.GetByTokenHashAsync(tokenHash, cancellationToken)
            : null;
}
