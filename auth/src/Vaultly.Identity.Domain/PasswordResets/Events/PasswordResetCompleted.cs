using Vaultly.Core;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.PasswordResets.Events;

public sealed record PasswordResetCompleted(PasswordResetId PasswordResetId, UserId UserId) : DomainEvent;
