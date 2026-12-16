using Vaultly.Core;
using Vaultly.Identity.Domain.AuthorizationRequests;

namespace Vaultly.Identity.Domain.Registrations.Events;

public sealed record RegistrationStarted(RegistrationId RegistrationId, AuthorizationRequestId AuthorizationRequestId, DateTimeOffset ExpiresAt) : DomainEvent;
