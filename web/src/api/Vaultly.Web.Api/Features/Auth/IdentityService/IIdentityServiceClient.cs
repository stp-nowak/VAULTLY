using Vaultly.Identity.ApiContracts;

namespace Vaultly.Web.Api.Features.Auth.IdentityService;

/// <summary>
/// Server-to-server client of the Identity service (<c>./auth</c>). Tokens obtained here stay on the server.
/// </summary>
public interface IIdentityServiceClient
{
    /// <summary>Authorization code grant with the PKCE verifier and the redirect URI used at <c>/authorize</c>.</summary>
    Task<IdentityTokenSet> ExchangeCodeAsync(string code, string codeVerifier, string redirectUri, CancellationToken cancellationToken);

    /// <summary>Rotates tokens; <c>null</c> when the refresh token is rejected (the session has ended).</summary>
    Task<IdentityTokenSet?> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Revokes the refresh token, which ends the Identity session.</summary>
    Task RevokeAsync(string refreshToken, CancellationToken cancellationToken);

    Task<IReadOnlyList<SessionResponse>> GetSessionsAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>Returns <c>false</c> when the session does not exist.</summary>
    Task<bool> RevokeSessionAsync(string accessToken, Guid sessionId, CancellationToken cancellationToken);

    Task<TwoFactorSettingsResult<TwoFactorStatusResponse>> GetTwoFactorStatusAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>Starts turning a method on (or shows the setup already started); <paramref name="restart"/> starts over.</summary>
    Task<TwoFactorSettingsResult<TwoFactorSetupResponse>> StartTwoFactorSetupAsync(
        string accessToken, string method, bool restart, CancellationToken cancellationToken);

    Task<TwoFactorSettingsResult<TwoFactorSetupConfirmedResponse>> ConfirmTwoFactorSetupAsync(
        string accessToken, string method, TwoFactorCodeRequest request, CancellationToken cancellationToken);

    /// <summary>Returns the refusal, or <c>null</c> when the default changed.</summary>
    Task<TwoFactorSettingsError?> ChooseDefaultTwoFactorMethodAsync(
        string accessToken, DefaultTwoFactorMethodRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Opens the step that confirms a settings change: on <paramref name="method"/> or, without one, the pending or
    /// default method; <paramref name="resend"/> sends a new code.
    /// </summary>
    Task<TwoFactorSettingsResult<TwoFactorConfirmationResponse>> StartTwoFactorConfirmationAsync(
        string accessToken, string? method, bool resend, CancellationToken cancellationToken);

    /// <summary>Returns the refusal, or <c>null</c> when the method is off.</summary>
    Task<TwoFactorSettingsError?> DisableTwoFactorMethodAsync(
        string accessToken, string method, AccountChangeRequest request, CancellationToken cancellationToken);

    Task<TwoFactorSettingsResult<RecoveryCodesResponse>> ReplaceRecoveryCodesAsync(
        string accessToken, AccountChangeRequest request, CancellationToken cancellationToken);
}
