using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain.PasswordResets;

namespace Vaultly.Identity.Application.Features.Passwords.CancelPasswordReset;

public sealed class CancelPasswordResetHandler(
    IPasswordResetRepository passwordResetRepository,
    IUnitOfWork unitOfWork,
    ITokenHasher tokenHasher,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<CancelPasswordResetCommand>
{
    private readonly IPasswordResetRepository _passwordResetRepository = passwordResetRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<CancelPasswordResetHandler>();

    public async Task Handle(CancelPasswordResetCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        if (SubmittedTokens.HashOrNull(request.Token, _tokenHasher) is not { } tokenHash
            || await _passwordResetRepository.GetByTokenHashAsync(tokenHash, cancellationToken) is not { } reset
            || !reset.IsPending(now))
        {
            return;
        }

        reset.Cancel(now);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.Warning("User {UserId} cancelled a password reset link they did not ask for", reset.UserId.Value);
    }
}
