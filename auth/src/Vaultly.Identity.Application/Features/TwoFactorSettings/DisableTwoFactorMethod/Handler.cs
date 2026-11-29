using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.DisableTwoFactorMethod;

public sealed class DisableTwoFactorMethodHandler(
    IUserRepository userRepository,
    ITwoFactorConfirmationRepository confirmationRepository,
    IKnownDeviceRepository knownDeviceRepository,
    IUnitOfWork unitOfWork,
    TwoFactorMethods twoFactorMethods,
    ITokenHasher tokenHasher,
    IEmailQueue emailQueue,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<DisableTwoFactorMethodCommand>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ITwoFactorConfirmationRepository _confirmationRepository = confirmationRepository;
    private readonly IKnownDeviceRepository _knownDeviceRepository = knownDeviceRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<DisableTwoFactorMethodHandler>();

    public async Task Handle(DisableTwoFactorMethodCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var user = await AccountChangeConfirmations.LoadUserAsync(_userRepository, request.UserId, cancellationToken);
        user.GetTwoFactorCredential(request.Method);

        await AccountChangeConfirmations.ConfirmAsync(
            _confirmationRepository, _unitOfWork, _twoFactorMethods, _tokenHasher, _logger,
            user, request.SessionId, request.Code, now, cancellationToken);

        user.DisableTwoFactor(request.Method);
        if (_twoFactorMethods.RecoveryCodesMethod(user.EnabledTwoFactorMethods, user.DefaultTwoFactorMethod) is null)
        {
            user.DiscardRecoveryCodes();
        }

        // A browser trusted while the method was on skipped a step the user may now want everywhere.
        foreach (var device in await _knownDeviceRepository.GetAllForUserAsync(user.Id, cancellationToken))
        {
            device.ForgetTwoFactorTrust();
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _emailQueue.Enqueue(TwoFactorChangedEmail.MethodTurnedOff(user));
        _logger.Information("User {UserId} turned off two-step verification with {TwoFactorMethod}", user.Id.Value, request.Method);
    }
}
