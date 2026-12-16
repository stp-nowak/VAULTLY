using Vaultly.Core;

namespace Vaultly.Identity.Domain.Registrations.Events;

public sealed record RegistrationCompleted(RegistrationId RegistrationId) : DomainEvent;
