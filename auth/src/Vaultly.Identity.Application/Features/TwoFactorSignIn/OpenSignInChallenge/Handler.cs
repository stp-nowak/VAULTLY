using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.OpenSignInChallenge;

public sealed class OpenSignInChallengeHandler(
    ITwoFactorChallengeRepository challengeRepository,
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    IKnownDeviceRepository knownDeviceRepository,
    IUnitOfWork unitOfWork,
    ITokenHasher tokenHasher,
    TwoFactorMethods twoFactorMethods,
    SignInGate signInGate,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<OpenSignInChallengeCommand, OpenSignInChallengeResult>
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
    private readonly ILogger _logger = logger.ForContext<OpenSignInChallengeHandler>();

    public async Task<OpenSignInChallengeResult> Handle(OpenSignInChallengeCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var pending = await SignInChallenges.LoadAsync(
            _challengeRepository, _authorizationRequestRepository, _userRepository, _tokenHasher,
            request.AuthorizationRequestId, request.ChallengeToken, now, cancellationToken);
        var user = pending.User;

        var knownDevice = await DeviceRecognition.FindAsync(_knownDeviceRepository, _tokenHasher, user.Id, request.DeviceToken, cancellationToken);
        if (!user.HasTwoFactor || knownDevice?.IsTrustedForTwoFactor(now) == true)
        {
            var completed = SignInChallenges.Pass(
                pending, _signInGate, Context(request), knownDevice, DeviceHandling.Remember, secondFactorVerified: false, now);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.Information("Skipped the two-factor step for user {UserId} on a trusted browser", user.Id.Value);
            return new OpenSignInChallengeResult(completed, null);
        }

        if (pending.Challenge.ActiveMethod is not { } active || !user.EnabledTwoFactorMethods.Contains(active))
        {
            await SignInChallenges.StartStepAsync(pending, _twoFactorMethods, user.DefaultTwoFactorMethod!.Value, now, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new OpenSignInChallengeResult(null, SignInChallenges.Describe(pending, _twoFactorMethods));
    }

    private static SignInContext Context(OpenSignInChallengeCommand request)
        => new(request.UserAgent, request.IpAddress, request.DeviceToken);
}
