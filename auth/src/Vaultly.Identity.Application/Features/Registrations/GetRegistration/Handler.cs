using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Application.SignIn;

namespace Vaultly.Identity.Application.Features.Registrations.GetRegistration;

public sealed class GetRegistrationHandler(
    IRegistrationReadService registrationReadService,
    ITokenHasher tokenHasher,
    TimeProvider clock) : IQueryHandler<GetRegistrationQuery, RegistrationDto?>
{
    private readonly IRegistrationReadService _registrationReadService = registrationReadService;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly TimeProvider _clock = clock;

    public async Task<RegistrationDto?> Handle(GetRegistrationQuery request, CancellationToken cancellationToken)
        => SubmittedTokens.HashOrNull(request.Token, _tokenHasher) is { } tokenHash
            ? await _registrationReadService.FindPendingAsync(tokenHash, _clock.GetUtcNow(), cancellationToken)
            : null;
}
