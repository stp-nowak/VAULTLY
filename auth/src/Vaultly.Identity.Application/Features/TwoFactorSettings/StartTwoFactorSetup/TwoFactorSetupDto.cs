using Vaultly.Identity.Application.TwoFactor;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings.StartTwoFactorSetup;

/// <summary>What the setup dialog shows.</summary>
/// <param name="ResendAvailableAt">When a new code may be sent; <c>null</c> when the method sends none.</param>
public sealed record TwoFactorSetupDto(TwoFactorPrompt Prompt, DateTimeOffset? ResendAvailableAt);
