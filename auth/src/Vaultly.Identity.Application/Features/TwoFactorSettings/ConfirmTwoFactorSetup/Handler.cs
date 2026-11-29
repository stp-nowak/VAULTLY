using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.TwoFactorSetups;
using Vaultly.Identity.Domain.TwoFactorSetups.Exceptions;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.ConfirmTwoFactorSetup;

public sealed class ConfirmTwoFactorSetupHandler(
    IUserRepository userRepository,
    ITwoFactorSetupRepository setupRepository,
    IUnitOfWork unitOfWork,
    TwoFactorMethods twoFactorMethods,
    IOneTimeCodeGenerator codeGenerator,
    ITokenHasher tokenHasher,
    IEmailQueue emailQueue,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<ConfirmTwoFactorSetupCommand, ConfirmedTwoFactorSetupDto>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ITwoFactorSetupRepository _setupRepository = setupRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;
    private readonly IOneTimeCodeGenerator _codeGenerator = codeGenerator;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<ConfirmTwoFactorSetupHandler>();

    public async Task<ConfirmedTwoFactorSetupDto> Handle(ConfirmTwoFactorSetupCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var user = await AccountChangeConfirmations.LoadUserAsync(_userRepository, request.UserId, cancellationToken);
        var setup = await _setupRepository.GetAsync(user.Id, request.Method, cancellationToken) ?? throw new TwoFactorSetupExpiredException();
        setup.EnsurePending(now);

        var provider = _twoFactorMethods.For(request.Method);
        var check = provider.CheckSetup(setup.State, request.Code, now);
        if (!check.Succeeded)
        {
            setup.RecordFailedAttempt(now);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.Warning(
                "Wrong code setting up {TwoFactorMethod} for user {UserId}, attempt {Attempt} of {MaxAttempts}",
                request.Method, user.Id.Value, setup.FailedAttempts, TwoFactorSetup.MaxFailedAttempts);
            throw new TwoFactorCodeRejectedException();
        }

        setup.Complete(now);
        user.EnableTwoFactor(request.Method, check.CredentialState, now);
        var recoveryCodes = provider.IssuesRecoveryCodes && user.UnusedRecoveryCodes == 0
            ? RecoveryCodeIssuer.Replace(user, _codeGenerator, _tokenHasher)
            : null;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _emailQueue.Enqueue(TwoFactorChangedEmail.MethodTurnedOn(user));
        _logger.Information("User {UserId} turned on two-step verification with {TwoFactorMethod}", user.Id.Value, request.Method);
        return new ConfirmedTwoFactorSetupDto(recoveryCodes);
    }
}
