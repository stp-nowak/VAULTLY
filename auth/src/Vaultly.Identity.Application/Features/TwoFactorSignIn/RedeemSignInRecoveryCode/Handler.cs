using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.RedeemSignInRecoveryCode;

public sealed class RedeemSignInRecoveryCodeHandler(
    ITwoFactorChallengeRepository challengeRepository,
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    IKnownDeviceRepository knownDeviceRepository,
    IUnitOfWork unitOfWork,
    ITokenHasher tokenHasher,
    SignInGate signInGate,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<RedeemSignInRecoveryCodeCommand, AuthCallbackResult>
{
    private readonly ITwoFactorChallengeRepository _challengeRepository = challengeRepository;
    private readonly IAuthorizationRequestRepository _authorizationRequestRepository = authorizationRequestRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IKnownDeviceRepository _knownDeviceRepository = knownDeviceRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly SignInGate _signInGate = signInGate;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<RedeemSignInRecoveryCodeHandler>();

    public async Task<AuthCallbackResult> Handle(RedeemSignInRecoveryCodeCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var pending = await SignInChallenges.LoadAsync(
            _challengeRepository, _authorizationRequestRepository, _userRepository, _tokenHasher,
            request.AuthorizationRequestId, request.ChallengeToken, now, cancellationToken);
        var (challenge, _, user) = pending;

        var code = OneTimeCodes.Normalize(request.Code);
        if (code.Length == 0 || !user.RedeemRecoveryCode(new TokenHash(_tokenHasher.HashToken(code)), now))
        {
            challenge.RecordFailedAttempt(now);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.Warning(
                "Wrong recovery code for user {UserId}, attempt {Attempt} of {MaxAttempts}",
                user.Id.Value, challenge.FailedAttempts, TwoFactorChallenge.MaxFailedAttempts);
            throw new TwoFactorCodeRejectedException();
        }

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
        _logger.Information("User {UserId} signed in with a recovery code, {CodesLeft} left", user.Id.Value, user.UnusedRecoveryCodes);
        return result;
    }
}
