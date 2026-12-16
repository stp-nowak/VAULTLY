using Vaultly.Core;

namespace Vaultly.Identity.Domain.Registrations.Events;

public sealed record RegistrationCancelled(RegistrationId RegistrationId) : DomainEvent;
