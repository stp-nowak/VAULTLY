using Vaultly.Core;

namespace Vaultly.Identity.Domain.TwoFactorChallenges.Exceptions;

public sealed class TwoFactorResendTooSoonException(DateTimeOffset availableAt)
    : DomainException("A new code cannot be sent yet.")
{
    public DateTimeOffset AvailableAt { get; } = availableAt;
}
