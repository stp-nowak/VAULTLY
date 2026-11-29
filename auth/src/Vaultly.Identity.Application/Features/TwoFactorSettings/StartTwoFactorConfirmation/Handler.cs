using Microsoft.Extensions.Options;

using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.TwoFactor;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorConfirmations;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Domain.Users.TwoFactor.Exceptions;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorConfirmation;

public sealed class StartTwoFactorConfirmationHandler(
    IUserRepository userRepository,
    ITwoFactorConfirmationRepository confirmationRepository,
    IUnitOfWork unitOfWork,
    TwoFactorMethods twoFactorMethods,
    IOptions<IdentityOptions> identityOptions,
    TimeProvider clock) : ICommandHandler<StartTwoFactorConfirmationCommand, TwoFactorConfirmationDto>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly ITwoFactorConfirmationRepository _confirmationRepository = confirmationRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;
    private readonly IdentityOptions _identityOptions = identityOptions.Value;
    private readonly TimeProvider _clock = clock;

    public async Task<TwoFactorConfirmationDto> Handle(StartTwoFactorConfirmationCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var user = await AccountChangeConfirmations.LoadUserAsync(_userRepository, request.UserId, cancellationToken);
        var defaultMethod = user.DefaultTwoFactorMethod ?? throw new TwoFactorNotEnabledException();

        var confirmation = await _confirmationRepository.GetLatestAsync(user.Id, SessionId.From(request.SessionId), cancellationToken);
        if (confirmation is null || !confirmation.IsPending(now))
        {
            confirmation = TwoFactorConfirmation.Start(
                user.Id, SessionId.From(request.SessionId), confirmation, now, now.AddMinutes(_identityOptions.TwoFactorChallengeTtlMinutes));
            _confirmationRepository.Add(confirmation);
        }

        var method = request.Method ?? confirmation.ActiveMethod ?? defaultMethod;
        user.GetTwoFactorCredential(method);
        if (request.Resend || !confirmation.TryResume(method, now))
        {
            await AccountChangeConfirmations.StartStepAsync(confirmation, user, _twoFactorMethods, method, now, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return AccountChangeConfirmations.Describe(confirmation, user, _twoFactorMethods);
    }
}
