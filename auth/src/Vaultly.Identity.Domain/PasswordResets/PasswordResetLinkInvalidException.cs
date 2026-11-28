using Vaultly.Core;

namespace Vaultly.Identity.Domain.PasswordResets;

/// <summary>Thrown when a password reset link is unknown, expired, already used, replaced or cancelled.</summary>
public sealed class PasswordResetLinkInvalidException()
    : DomainException("The password reset link is no longer valid.");
