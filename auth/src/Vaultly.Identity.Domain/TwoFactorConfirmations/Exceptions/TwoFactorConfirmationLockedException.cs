using Vaultly.Core;

namespace Vaultly.Identity.Domain.TwoFactorConfirmations.Exceptions;

/// <summary>Too many wrong codes in this session; a new confirmation can start at <see cref="AvailableAt"/>.</summary>
public sealed class TwoFactorConfirmationLockedException(DateTimeOffset availableAt)
    : DomainException("Too many wrong codes. Try again later.")
{
    public DateTimeOffset AvailableAt { get; } = availableAt;
}
