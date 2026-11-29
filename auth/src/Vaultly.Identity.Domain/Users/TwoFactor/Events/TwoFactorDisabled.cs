using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor.Events;

public sealed record TwoFactorDisabled(UserId UserId, TwoFactorMethod Method) : DomainEvent;
