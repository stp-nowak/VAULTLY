using Vaultly.Identity.Application.Models;

namespace Vaultly.Identity.Api.Http;

/// <summary>The cookies of a finished sign-in.</summary>
public static class SignedIn
{
    /// <summary>Sets the SSO cookie (and the device cookie, if any) and returns where the browser goes next.</summary>
    public static string Write(HttpResponse response, AuthCallbackResult result)
    {
        SsoCookie.Set(response, result.SsoToken, result.SsoExpiresAt);
        if (result.DeviceToken is { } deviceToken)
        {
            DeviceCookie.Set(response, deviceToken);
        }

        TwoFactorChallengeCookie.Clear(response);
        return result.RedirectUrl;
    }
}
