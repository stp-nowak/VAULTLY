using Vaultly.Core;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Domain.TwoFactorChallenges.Events;

public sealed record TwoFactorChallengePassed(TwoFactorChallengeId ChallengeId, UserId UserId) : DomainEvent;
