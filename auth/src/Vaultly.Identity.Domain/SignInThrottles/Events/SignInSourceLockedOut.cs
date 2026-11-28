using Vaultly.Core;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.SignInThrottles.Events;

public sealed record SignInSourceLockedOut(UserId UserId, SignInSourceKind SourceKind, DateTimeOffset LockedUntil) : DomainEvent;
