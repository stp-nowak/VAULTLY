using Vaultly.Core;

namespace Vaultly.Identity.Domain.Users.TwoFactor.Events;

public sealed record TwoFactorEnabled(UserId UserId, TwoFactorMethod Method) : DomainEvent;
