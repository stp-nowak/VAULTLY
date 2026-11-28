using System.Net.Http.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Options;

using Serilog;

using Vaultly.Identity.Application.Security;

namespace Vaultly.Identity.Infrastructure.Captcha;

public sealed class TurnstileCaptchaVerifier(IHttpClientFactory httpClientFactory, IOptions<CaptchaOptions> options, ILogger logger)
    : ICaptchaVerifier
{
    /// <summary>Turnstile tokens are at most this long; longer input is refused without a call.</summary>
    public const int MaxTokenLength = 2048;

    private readonly HttpClient _httpClient = httpClientFactory.CreateClient(nameof(TurnstileCaptchaVerifier));
    private readonly CaptchaOptions _options = options.Value;
    private readonly ILogger _logger = logger.ForContext<TurnstileCaptchaVerifier>();

    public string SiteKey => _options.SiteKey;

    public async Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaxTokenLength)
        {
            return false;
        }

        var form = new Dictionary<string, string> { ["secret"] = _options.SecretKey, ["response"] = token };
        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            form["remoteip"] = remoteIp;
        }

        try
        {
            using var response = await _httpClient.PostAsync(_options.VerifyEndpoint, new FormUrlEncodedContent(form), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("CAPTCHA verification answered {StatusCode}", (int)response.StatusCode);
                return false;
            }

            var result = await response.Content.ReadFromJsonAsync<SiteVerifyResponse>(cancellationToken);
            if (result is not { Success: true })
            {
                _logger.Information("CAPTCHA refused: {ErrorCodes}", result?.ErrorCodes ?? []);
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException
                                   || ex is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.Warning(ex, "CAPTCHA verification failed");
            return false;
        }
    }

    private sealed record SiteVerifyResponse(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("error-codes")] string[]? ErrorCodes);
}
