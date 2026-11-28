using Vaultly.Identity.Application.Security;

namespace Vaultly.Identity.Application.Tests;

internal sealed class FakeCaptcha(bool solved = true) : ICaptchaVerifier
{
    public const string Key = "test-site-key";

    public string SiteKey => Key;

    public List<(string? Token, string? RemoteIp)> Checked { get; } = [];

    public Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken)
    {
        Checked.Add((token, remoteIp));
        return Task.FromResult(solved);
    }
}
