using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.PasswordResets;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.SignInThrottles;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.Passwords;

namespace Vaultly.Identity.Application.Features.Passwords.ResetPassword;

public sealed class ResetPasswordHandler(
    IPasswordResetRepository passwordResetRepository,
    IUserRepository userRepository,
    ISessionRepository sessionRepository,
    ISignInThrottleRepository signInThrottleRepository,
    IKnownDeviceRepository knownDeviceRepository,
    ISignInSettingsRepository signInSettingsRepository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenHasher tokenHasher,
    TimeProvider clock,
    ILogger logger) : ICommandHandler<ResetPasswordCommand>
{
    private readonly IPasswordResetRepository _passwordResetRepository = passwordResetRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ISessionRepository _sessionRepository = sessionRepository;
    private readonly ISignInThrottleRepository _signInThrottleRepository = signInThrottleRepository;
    private readonly IKnownDeviceRepository _knownDeviceRepository = knownDeviceRepository;
    private readonly ISignInSettingsRepository _signInSettingsRepository = signInSettingsRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IPasswordHasher _passwordHasher = passwordHasher;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly TimeProvider _clock = clock;
    private readonly ILogger _logger = logger.ForContext<ResetPasswordHandler>();

    public async Task Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        await SignInMethodGuard.EnsurePasswordUsableAsync(_signInSettingsRepository, cancellationToken);

        var password = new Password(request.Password);
        var reset = await FindAsync(request.Token, cancellationToken) ?? throw new PasswordResetLinkInvalidException();
        var user = await _userRepository.GetByIdAsync(reset.UserId, cancellationToken) ?? throw new PasswordResetLinkInvalidException();

        var now = _clock.GetUtcNow();
        reset.Redeem(now);
        user.ResetPassword(_passwordHasher.Hash(password), now);

        // Wrong guesses at the old password no longer say anything about the new one.
        foreach (var throttle in await _signInThrottleRepository.GetAllForUserAsync(user.Id, cancellationToken))
        {
            _signInThrottleRepository.Remove(throttle);
        }

        // A browser trusted to skip the two-factor step may be the one whoever knew the old password used.
        foreach (var device in await _knownDeviceRepository.GetAllForUserAsync(user.Id, cancellationToken))
        {
            device.ForgetTwoFactorTrust();
        }

        // Whoever knew the old password may still be signed in.
        foreach (var session in await _sessionRepository.GetActiveForUserAsync(user.Id, cancellationToken))
        {
            session.RevokeWithTokens(now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.Information("Reset the password of user {UserId} and ended its sessions", user.Id.Value);
    }

    private async Task<PasswordReset?> FindAsync(string token, CancellationToken cancellationToken)
        => SubmittedTokens.HashOrNull(token, _tokenHasher) is { } tokenHash
            ? await _passwordResetRepository.GetByTokenHashAsync(tokenHash, cancellationToken)
            : null;
}
