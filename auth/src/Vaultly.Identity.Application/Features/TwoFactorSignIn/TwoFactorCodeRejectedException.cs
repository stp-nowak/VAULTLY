namespace Vaultly.Identity.Application.Features.TwoFactorSignIn;

/// <summary>A wrong two-factor or recovery code; the attempt was counted against the challenge.</summary>
public sealed class TwoFactorCodeRejectedException() : Exception("The code is not correct.");
