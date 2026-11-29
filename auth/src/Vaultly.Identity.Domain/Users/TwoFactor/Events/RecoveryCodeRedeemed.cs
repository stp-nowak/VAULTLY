using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor.Events;

public sealed record RecoveryCodeRedeemed(UserId UserId, int CodesLeft) : DomainEvent;
