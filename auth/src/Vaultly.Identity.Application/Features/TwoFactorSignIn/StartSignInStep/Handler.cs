using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSignIn.StartSignInStep;

public sealed class StartSignInStepHandler(
    ITwoFactorChallengeRepository challengeRepository,
    IAuthorizationRequestRepository authorizationRequestRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    ITokenHasher tokenHasher,
    TwoFactorMethods twoFactorMethods,
    TimeProvider clock) : ICommandHandler<StartSignInStepCommand, TwoFactorChallengeDto>
{
    private readonly ITwoFactorChallengeRepository _challengeRepository = challengeRepository;
    private readonly IAuthorizationRequestRepository _authorizationRequestRepository = authorizationRequestRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;
    private readonly TimeProvider _clock = clock;

    public async Task<TwoFactorChallengeDto> Handle(StartSignInStepCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var pending = await SignInChallenges.LoadAsync(
            _challengeRepository, _authorizationRequestRepository, _userRepository, _tokenHasher,
            request.AuthorizationRequestId, request.ChallengeToken, now, cancellationToken);
        pending.User.GetTwoFactorCredential(request.Method);

        if (request.Resend || !pending.Challenge.TryResume(request.Method, now))
        {
            await SignInChallenges.StartStepAsync(pending, _twoFactorMethods, request.Method, now, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return SignInChallenges.Describe(pending, _twoFactorMethods);
    }
}
