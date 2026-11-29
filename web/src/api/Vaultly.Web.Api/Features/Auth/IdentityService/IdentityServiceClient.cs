using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Options;

using Vaultly.Identity.ApiContracts;

namespace Vaultly.Web.Api.Features.Auth.IdentityService;

/// <summary>
/// OIDC confidential client of the Identity service: token and revocation endpoints authenticated with the client
/// secret, session management with the user's access token.
/// </summary>
public sealed class IdentityServiceClient(HttpClient httpClient, IOptions<AuthOptions> options, TimeProvider timeProvider) : IIdentityServiceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(WireName.Policy, allowIntegerValues: false) },
    };

    private readonly HttpClient _httpClient = httpClient;
    private readonly AuthOptions _options = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider;

    /// <inheritdoc />
    public async Task<IdentityTokenSet> ExchangeCodeAsync(string code, string codeVerifier, string redirectUri, CancellationToken cancellationToken)
    {
        using var response = await PostFormAsync("token", new Dictionary<string, string>
        {
            [TokenRequestFields.GrantType] = WireName.Of(GrantType.AuthorizationCode),
            [TokenRequestFields.Code] = code,
            [TokenRequestFields.CodeVerifier] = codeVerifier,
            [TokenRequestFields.RedirectUri] = redirectUri,
        }, cancellationToken);

        EnsureSuccess(response, "exchange authorization code");
        return await ReadTokenSetAsync(response, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IdentityTokenSet?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var response = await PostFormAsync("token", new Dictionary<string, string>
        {
            [TokenRequestFields.GrantType] = WireName.Of(GrantType.RefreshToken),
            [TokenRequestFields.RefreshToken] = refreshToken,
        }, cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return null;
        }

        EnsureSuccess(response, "refresh session");
        return await ReadTokenSetAsync(response, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var response = await PostFormAsync("revoke", new Dictionary<string, string>
        {
            [TokenRequestFields.Token] = refreshToken,
            [TokenRequestFields.TokenTypeHint] = WireName.Of(TokenTypeHint.RefreshToken),
        }, cancellationToken);

        EnsureSuccess(response, "revoke token");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SessionResponse>> GetSessionsAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "sessions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        EnsureSuccess(response, "list sessions");

        var body = await response.Content.ReadFromJsonAsync<SessionsResponse>(JsonOptions, cancellationToken);
        return body?.Sessions ?? [];
    }

    /// <inheritdoc />
    public async Task<bool> RevokeSessionAsync(string accessToken, Guid sessionId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"sessions/{sessionId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        EnsureSuccess(response, "revoke session");
        return true;
    }

    /// <inheritdoc />
    public Task<TwoFactorSettingsResult<TwoFactorStatusResponse>> GetTwoFactorStatusAsync(string accessToken, CancellationToken cancellationToken)
        => SendTwoFactorAsync<TwoFactorStatusResponse>(HttpMethod.Get, TwoFactorPath(), accessToken, null, cancellationToken);

    /// <inheritdoc />
    public Task<TwoFactorSettingsResult<TwoFactorSetupResponse>> StartTwoFactorSetupAsync(
        string accessToken, string method, bool restart, CancellationToken cancellationToken)
        => SendTwoFactorAsync<TwoFactorSetupResponse>(
            HttpMethod.Post, TwoFactorPath("methods", method, "setup", restart ? "restart" : null), accessToken, null, cancellationToken);

    /// <inheritdoc />
    public Task<TwoFactorSettingsResult<TwoFactorSetupConfirmedResponse>> ConfirmTwoFactorSetupAsync(
        string accessToken, string method, TwoFactorCodeRequest request, CancellationToken cancellationToken)
        => SendTwoFactorAsync<TwoFactorSetupConfirmedResponse>(
            HttpMethod.Post, TwoFactorPath("methods", method, "confirm"), accessToken, request, cancellationToken);

    /// <inheritdoc />
    public async Task<TwoFactorSettingsError?> ChooseDefaultTwoFactorMethodAsync(
        string accessToken, DefaultTwoFactorMethodRequest request, CancellationToken cancellationToken)
        => (await SendTwoFactorAsync<object>(HttpMethod.Put, TwoFactorPath("default"), accessToken, request, cancellationToken)).Error;

    /// <inheritdoc />
    public Task<TwoFactorSettingsResult<TwoFactorConfirmationResponse>> StartTwoFactorConfirmationAsync(
        string accessToken, string? method, bool resend, CancellationToken cancellationToken)
        => SendTwoFactorAsync<TwoFactorConfirmationResponse>(
            HttpMethod.Post,
            method is null ? TwoFactorPath("confirmation") : TwoFactorPath("confirmation", "methods", method, resend ? "resend" : null),
            accessToken,
            null,
            cancellationToken);

    /// <inheritdoc />
    public async Task<TwoFactorSettingsError?> DisableTwoFactorMethodAsync(
        string accessToken, string method, AccountChangeRequest request, CancellationToken cancellationToken)
        => (await SendTwoFactorAsync<object>(HttpMethod.Post, TwoFactorPath("methods", method, "disable"), accessToken, request, cancellationToken)).Error;

    /// <inheritdoc />
    public Task<TwoFactorSettingsResult<RecoveryCodesResponse>> ReplaceRecoveryCodesAsync(
        string accessToken, AccountChangeRequest request, CancellationToken cancellationToken)
        => SendTwoFactorAsync<RecoveryCodesResponse>(HttpMethod.Post, TwoFactorPath("recovery-codes"), accessToken, request, cancellationToken);

    /// <summary><c>account/two-factor/…</c> with each segment escaped, so a method name can never change the path.</summary>
    private static string TwoFactorPath(params string?[] segments)
        => string.Join('/', new[] { "account", "two-factor" }.Concat(segments.OfType<string>().Select(Uri.EscapeDataString)));

    /// <summary>
    /// Calls a two-step verification settings endpoint with the access token. A refusal (400 with an error body)
    /// becomes <see cref="TwoFactorSettingsResult{T}.Error"/>; anything else unexpected, 401 included, throws
    /// <see cref="IdentityServiceException"/>.
    /// </summary>
    private async Task<TwoFactorSettingsResult<T>> SendTwoFactorAsync<T>(
        HttpMethod method, string path, string accessToken, object? body, CancellationToken cancellationToken)
        where T : class
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest
            && await ReadOrNullAsync<TwoFactorSettingsErrorResponse>(response, cancellationToken) is { } refusal)
        {
            return new TwoFactorSettingsResult<T>(null, refusal.Error);
        }

        EnsureSuccess(response, $"{method} {path}");
        var value = response.StatusCode == HttpStatusCode.NoContent
            ? null
            : await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        return new TwoFactorSettingsResult<T>(value, null);
    }

    private static async Task<T?> ReadOrNullAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private Task<HttpResponseMessage> PostFormAsync(string path, Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        form[TokenRequestFields.ClientId] = _options.ClientId;
        form[TokenRequestFields.ClientSecret] = _options.ClientSecret;
        return _httpClient.PostAsync(path, new FormUrlEncodedContent(form), cancellationToken);
    }

    private async Task<IdentityTokenSet> ReadTokenSetAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions, cancellationToken)
                   ?? throw new IdentityServiceException((int)response.StatusCode, "Identity service returned an empty token response.");

        var now = _timeProvider.GetUtcNow();
        return new IdentityTokenSet(
            body.AccessToken,
            now.AddSeconds(body.ExpiresIn),
            body.RefreshToken,
            now.AddSeconds(body.RefreshExpiresIn),
            body.SessionId,
            new AuthenticatedUser(body.User.Id, body.User.Email, body.User.Name));
    }

    private static void EnsureSuccess(HttpResponseMessage response, string operation)
    {
        // The body is not logged or surfaced: it may echo request data.
        if (!response.IsSuccessStatusCode)
        {
            throw new IdentityServiceException(
                (int)response.StatusCode,
                $"Identity service failed to {operation} (HTTP {(int)response.StatusCode}).");
        }
    }
}
