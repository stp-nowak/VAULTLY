using Microsoft.Extensions.Options;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.TwoFactorSetups;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorSetup;

public sealed class StartTwoFactorSetupHandler(
    IUserRepository userRepository,
    ITwoFactorSetupRepository setupRepository,
    IUnitOfWork unitOfWork,
    TwoFactorMethods twoFactorMethods,
    IOptions<IdentityOptions> identityOptions,
    TimeProvider clock) : ICommandHandler<StartTwoFactorSetupCommand, TwoFactorSetupDto>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ITwoFactorSetupRepository _setupRepository = setupRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;
    private readonly IdentityOptions _identityOptions = identityOptions.Value;
    private readonly TimeProvider _clock = clock;

    public async Task<TwoFactorSetupDto> Handle(StartTwoFactorSetupCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var user = await AccountChangeConfirmations.LoadUserAsync(_userRepository, request.UserId, cancellationToken);
        if (user.EnabledTwoFactorMethods.Contains(request.Method))
        {
            throw new TwoFactorMethodAlreadyEnabledException(request.Method);
        }

        var provider = _twoFactorMethods.For(request.Method);
        var setup = await _setupRepository.GetAsync(user.Id, request.Method, cancellationToken);
        if (setup is not null && setup.IsPending(now) && !request.Restart)
        {
            return new TwoFactorSetupDto(provider.DescribeSetup(user, setup.State), setup.ResendAvailableAt);
        }

        setup?.EnsureCanRestart(now);
        var step = await provider.StartSetupAsync(user, cancellationToken);
        var expiresAt = now.AddMinutes(_identityOptions.TwoFactorChallengeTtlMinutes);
        if (setup is null)
        {
            setup = TwoFactorSetup.Start(user.Id, request.Method, step.State, step.ResendInterval, now, expiresAt);
            _setupRepository.Add(setup);
        }
        else
        {
            setup.Restart(step.State, step.ResendInterval, now, expiresAt);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new TwoFactorSetupDto(step.Prompt, setup.ResendAvailableAt);
    }
}
