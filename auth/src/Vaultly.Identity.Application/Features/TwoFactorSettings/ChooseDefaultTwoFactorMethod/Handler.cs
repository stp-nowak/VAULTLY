using Vaultly.Core;
using Vaultly.Core.Messaging;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.ChooseDefaultTwoFactorMethod;

public sealed class ChooseDefaultTwoFactorMethodHandler(IUserRepository userRepository, IUnitOfWork unitOfWork)
    : ICommandHandler<ChooseDefaultTwoFactorMethodCommand>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    public async Task Handle(ChooseDefaultTwoFactorMethodCommand request, CancellationToken cancellationToken)
    {
        var user = await AccountChangeConfirmations.LoadUserAsync(_userRepository, request.UserId, cancellationToken);
        user.ChooseDefaultTwoFactorMethod(request.Method);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
