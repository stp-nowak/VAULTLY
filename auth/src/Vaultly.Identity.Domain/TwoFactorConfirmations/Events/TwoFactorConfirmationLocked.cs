using Vaultly.Core;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.TwoFactorConfirmations.Events;

public sealed record TwoFactorConfirmationLocked(TwoFactorConfirmationId ConfirmationId, UserId UserId) : DomainEvent;
