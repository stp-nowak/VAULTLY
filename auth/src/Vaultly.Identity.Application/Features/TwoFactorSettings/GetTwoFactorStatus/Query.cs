using Vaultly.Core.Messaging;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.GetTwoFactorStatus;

public sealed record GetTwoFactorStatusQuery(Guid UserId) : IQuery<TwoFactorStatusDto>;
