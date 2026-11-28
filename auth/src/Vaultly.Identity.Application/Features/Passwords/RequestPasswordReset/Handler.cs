using Microsoft.Extensions.Options;

using Serilog;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.PasswordResets;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.SignInMethods;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.Passwords.RequestPasswordReset;

public sealed class RequestPasswordResetHandler(
    IUserRepository userRepository,
    IPasswordResetRepository passwordResetRepository,
    ISignInSettingsRepository signInSettingsRepository,
    IUnitOfWork unitOfWork,
    ITokenGenerator tokenGenerator,
    ITokenHasher tokenHasher,
    IEmailQueue emailQueue,
    TimeProvider clock,
    IOptions<IdentityOptions> identityOptions,
    ILogger logger) : ICommandHandler<RequestPasswordResetCommand>
{
    private const int TokenBytes = 32;

    private readonly IUserRepository _userRepository = userRepository;
    private readonly IPasswordResetRepository _passwordResetRepository = passwordResetRepository;
    private readonly ISignInSettingsRepository _signInSettingsRepository = signInSettingsRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly ITokenGenerator _tokenGenerator = tokenGenerator;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly TimeProvider _clock = clock;
    private readonly IdentityOptions _identityOptions = identityOptions.Value;
    private readonly ILogger _logger = logger.ForContext<RequestPasswordResetHandler>();

    public async Task Handle(RequestPasswordResetCommand request, CancellationToken cancellationToken)
    {
        await SignInMethodGuard.EnsurePasswordUsableAsync(_signInSettingsRepository, cancellationToken);

        var email = new EmailAddress(request.Email);
        var now = _clock.GetUtcNow();
        var user = await _userRepository.GetByEmailAsync(email, cancellationToken);
        if (user is null)
        {
            return;
        }

        var previous = await _passwordResetRepository.GetLatestForUserAsync(user.Id, cancellationToken);
        if (previous is not null && !previous.AllowsAnotherAt(now))
        {
            return;
        }

        previous?.Cancel(now);
        var token = _tokenGenerator.GenerateToken(TokenBytes);
        var validFor = TimeSpan.FromMinutes(_identityOptions.PasswordResetTtlMinutes);
        _passwordResetRepository.Add(PasswordReset.Issue(user.Id, new TokenHash(_tokenHasher.HashToken(token)), now, now + validFor));
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _emailQueue.Enqueue(PasswordResetEmail.Compose(
            user,
            _identityOptions.ResolvePasswordResetUrl(token, request.AuthorizationRequestId),
            _identityOptions.ResolvePasswordResetCancelUrl(token),
            validFor));

        _logger.Information("Issued a password reset link for user {UserId}", user.Id.Value);
    }
}
