using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.VerifySignInStep;

public sealed class VerifySignInStepHandler(
    ITwoFactorChallengeRepository challengeRepository,
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    IKnownDeviceRepository knownDeviceRepository,
    IUnitOfWork unitOfWork,
    ITokenHasher tokenHasher,
    TwoFactorMethods twoFactorMethods,
    SignInGate signInGate,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<VerifySignInStepCommand, AuthCallbackResult>
{
    private readonly ITwoFactorChallengeRepository _challengeRepository = challengeRepository;
    private readonly IAuthorizationRequestRepository _authorizationRequestRepository = authorizationRequestRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IKnownDeviceRepository _knownDeviceRepository = knownDeviceRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;
    private readonly SignInGate _signInGate = signInGate;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<VerifySignInStepHandler>();

    public async Task<AuthCallbackResult> Handle(VerifySignInStepCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var pending = await SignInChallenges.LoadAsync(
            _challengeRepository, _authorizationRequestRepository, _userRepository, _tokenHasher,
            request.AuthorizationRequestId, request.ChallengeToken, now, cancellationToken);
        var (challenge, _, user) = pending;

        var step = challenge.ActiveStep ?? throw new TwoFactorCodeRejectedException();
        var credential = user.GetTwoFactorCredential(step.Method);
        var check = _twoFactorMethods.For(step.Method).Check(credential.State, step.State, request.Code, now);
        if (!check.Succeeded)
        {
            challenge.RecordFailedAttempt(now);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.Warning(
                "Wrong {TwoFactorMethod} code for user {UserId}, attempt {Attempt} of {MaxAttempts}",
                step.Method, user.Id.Value, challenge.FailedAttempts, TwoFactorChallenge.MaxFailedAttempts);
            throw new TwoFactorCodeRejectedException();
        }

        user.UpdateTwoFactorState(step.Method, check.CredentialState);
        var knownDevice = await DeviceRecognition.FindAsync(_knownDeviceRepository, _tokenHasher, user.Id, request.DeviceToken, cancellationToken);
        var result = SignInChallenges.Pass(
            pending,
            _signInGate,
            new SignInContext(request.UserAgent, request.IpAddress, request.DeviceToken),
            knownDevice,
            request.TrustDevice ? DeviceHandling.RememberAndTrust : DeviceHandling.Remember,
            secondFactorVerified: true,
            now);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.Information("User {UserId} passed the two-factor step with {TwoFactorMethod}", user.Id.Value, step.Method);
        return result;
    }
}
