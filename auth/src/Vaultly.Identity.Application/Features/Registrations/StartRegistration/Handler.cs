using Microsoft.Extensions.Options;

using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.AuthorizationRequests.Exceptions;
using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.Registrations.StartRegistration;

public sealed class StartRegistrationHandler(
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    IRegistrationRepository registrationRepository,
    ISignInSettingsRepository signInSettingsRepository,
    IUnitOfWork unitOfWork,
    ICaptchaVerifier captchaVerifier,
    ITokenGenerator tokenGenerator,
    ITokenHasher tokenHasher,
    IEmailQueue emailQueue,
    TimeProvider clock,
    IOptions<IdentityOptions> identityOptions,
    ILogger logger) : ICommandHandler<StartRegistrationCommand>
{
    private const int TokenBytes = 32;

    private readonly IAuthorizationRequestRepository _authorizationRequestRepository = authorizationRequestRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IRegistrationRepository _registrationRepository = registrationRepository;
    private readonly ISignInSettingsRepository _signInSettingsRepository = signInSettingsRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly ICaptchaVerifier _captchaVerifier = captchaVerifier;
    private readonly ITokenGenerator _tokenGenerator = tokenGenerator;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly TimeProvider _clock = clock;
    private readonly IdentityOptions _identityOptions = identityOptions.Value;
    private readonly ILogger _logger = logger.ForContext<StartRegistrationHandler>();

    public async Task Handle(StartRegistrationCommand request, CancellationToken cancellationToken)
    {
        await SignInMethodGuard.EnsurePasswordUsableAsync(_signInSettingsRepository, cancellationToken);
        if (!await _captchaVerifier.VerifyAsync(request.CaptchaToken, request.IpAddress, cancellationToken))
        {
            throw PasswordSignInException.CaptchaNotSolved();
        }

        var email = new EmailAddress(request.Email);
        var now = _clock.GetUtcNow();
        var authorizationRequest = await _authorizationRequestRepository.GetByIdAsync(
            AuthorizationRequestId.From(request.AuthorizationRequestId),
            cancellationToken) ?? throw new AuthorizationRequestNotFoundException();
        authorizationRequest.EnsurePending(now);

        // Links for an email that already has an account are issued too (and never work), so both answers take the same path and the same per-email limit.
        var previous = await _registrationRepository.GetLatestForEmailAsync(email, cancellationToken);
        if (previous is not null && !previous.AllowsAnotherAt(now))
        {
            return;
        }

        previous?.Cancel(now);
        var token = _tokenGenerator.GenerateToken(TokenBytes);
        var validFor = TimeSpan.FromMinutes(_identityOptions.RegistrationTtlMinutes);
        var registration = Registration.Start(email, authorizationRequest.Id, new TokenHash(_tokenHasher.HashToken(token)), now, now + validFor);
        _registrationRepository.Add(registration);
        authorizationRequest.KeepOpenUntil(registration.ExpiresAt, now);

        var existingUser = await _userRepository.GetByEmailAsync(email, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _emailQueue.Enqueue(existingUser is null
            ? RegistrationEmail.Compose(email, _identityOptions.ResolveRegistrationUrl(token), validFor)
            : AccountExistsEmail.Compose(
                existingUser,
                _identityOptions.ResolveSignInUrl(authorizationRequest.Id.Value),
                _identityOptions.ResolveForgotPasswordUrl(authorizationRequest.Id.Value)));

        _logger.Information(
            "Issued registration link {RegistrationId} for client {ClientId}",
            registration.Id.Value,
            authorizationRequest.ClientId.Value);
    }
}
