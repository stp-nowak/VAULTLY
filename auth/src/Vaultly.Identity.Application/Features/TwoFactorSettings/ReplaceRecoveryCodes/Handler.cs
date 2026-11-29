using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.ReplaceRecoveryCodes;

public sealed class ReplaceRecoveryCodesHandler(
    IUserRepository userRepository,
    ITwoFactorConfirmationRepository confirmationRepository,
    IUnitOfWork unitOfWork,
    TwoFactorMethods twoFactorMethods,
    IOneTimeCodeGenerator codeGenerator,
    ITokenHasher tokenHasher,
    IEmailQueue emailQueue,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<ReplaceRecoveryCodesCommand, IReadOnlyList<string>>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ITwoFactorConfirmationRepository _confirmationRepository = confirmationRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;
    private readonly IOneTimeCodeGenerator _codeGenerator = codeGenerator;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<ReplaceRecoveryCodesHandler>();

    public async Task<IReadOnlyList<string>> Handle(ReplaceRecoveryCodesCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var user = await AccountChangeConfirmations.LoadUserAsync(_userRepository, request.UserId, cancellationToken);
        if (_twoFactorMethods.RecoveryCodesMethod(user.EnabledTwoFactorMethods, user.DefaultTwoFactorMethod) is null)
        {
            throw new TwoFactorNotEnabledException();
        }

        await AccountChangeConfirmations.ConfirmAsync(
            _confirmationRepository, _unitOfWork, _twoFactorMethods, _tokenHasher, _logger,
            user, request.SessionId, request.Code, now, cancellationToken);

        var codes = RecoveryCodeIssuer.Replace(user, _codeGenerator, _tokenHasher);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _emailQueue.Enqueue(TwoFactorChangedEmail.RecoveryCodesReplaced(user));
        _logger.Information("User {UserId} replaced their recovery codes", user.Id.Value);
        return codes;
    }
}
