using Vaultly.Core.Messaging;
using Vaultly.Identity.Application.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;

public sealed class GetTwoFactorStatusHandler(ITwoFactorStatusReadService readService, TwoFactorMethods twoFactorMethods)
    : IQueryHandler<GetTwoFactorStatusQuery, TwoFactorStatusDto>
{
    private readonly ITwoFactorStatusReadService _readService = readService;
    private readonly TwoFactorMethods _twoFactorMethods = twoFactorMethods;

    public async Task<TwoFactorStatusDto> Handle(GetTwoFactorStatusQuery request, CancellationToken cancellationToken)
    {
        var summary = await _readService.GetAsync(request.UserId, cancellationToken) ?? throw new SignedInUserNotFoundException();
        return new TwoFactorStatusDto(
            [.. _twoFactorMethods.Available],
            summary.EnabledMethods,
            summary.DefaultMethod,
            summary.RecoveryCodesLeft,
            summary.EnabledMethods.Any(method => _twoFactorMethods.For(method).IssuesRecoveryCodes));
    }
}
