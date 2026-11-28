using Vaultly.Core;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.PasswordResets.Events;

public sealed record PasswordResetRequested(PasswordResetId PasswordResetId, UserId UserId, DateTimeOffset ExpiresAt) : DomainEvent;
