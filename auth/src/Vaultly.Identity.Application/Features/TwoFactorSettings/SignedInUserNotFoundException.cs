namespace Vaultly.Identity.Application.Features.TwoFactorSettings;

/// <summary>The access token belongs to a user who no longer exists.</summary>
public sealed class SignedInUserNotFoundException() : Exception("The signed-in user no longer exists.");
