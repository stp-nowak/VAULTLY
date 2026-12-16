using Vaultly.Core;

namespace Vaultly.Identity.Domain.Registrations;

/// <summary>Thrown when a registration link is unknown, expired, already used or replaced, or its email already has an account.</summary>
public sealed class RegistrationLinkInvalidException()
    : DomainException("The registration link is no longer valid.");
