using Vaultly.Core;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.TwoFactorChallenges.Events;

/// <summary>Too many wrong codes: the sign-in has to start again with the first step.</summary>
public sealed record TwoFactorChallengeLocked(TwoFactorChallengeId ChallengeId, UserId UserId) : DomainEvent;
