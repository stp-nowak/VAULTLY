using Vaultly.Identity.Domain.Users.TwoFactor;

namespace Vaultly.Identity.Domain.TwoFactorChallenges;

/// <summary>
/// One method the user tried during a challenge and what its provider needs to check the code (e.g. the emailed
/// code, encrypted). Part of the <see cref="TwoFactorChallenge"/> aggregate.
/// </summary>
public sealed class TwoFactorChallengeStep
{
    /// <summary>
    /// Required by EF Core.
    /// </summary>
    private TwoFactorChallengeStep()
    {
    }

    public TwoFactorMethod Method { get; private set; }
    public ProtectedState? State { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>When a new code may be sent; <c>null</c> for methods that send nothing.</summary>
    public DateTimeOffset? ResendAvailableAt { get; private set; }

    internal static TwoFactorChallengeStep Start(TwoFactorMethod method, ProtectedState? state, TimeSpan? resendInterval, DateTimeOffset now)
        => new() { Method = method, State = state, StartedAt = now, ResendAvailableAt = now + resendInterval };
}
