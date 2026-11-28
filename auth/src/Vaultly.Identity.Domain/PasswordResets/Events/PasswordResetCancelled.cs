using Vaultly.Core;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.PasswordResets.Events;

/// <summary>Raised when a pending link stops working before use: replaced by a newer link or cancelled by its recipient.</summary>
public sealed record PasswordResetCancelled(PasswordResetId PasswordResetId, UserId UserId) : DomainEvent;
