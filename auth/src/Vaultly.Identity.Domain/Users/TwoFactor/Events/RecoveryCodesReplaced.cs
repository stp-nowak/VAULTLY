using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor.Events;

public sealed record RecoveryCodesReplaced(UserId UserId, int Count) : DomainEvent;
