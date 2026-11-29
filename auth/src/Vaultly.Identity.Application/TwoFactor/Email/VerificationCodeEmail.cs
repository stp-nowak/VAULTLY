using System.Net;

using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.TwoFactor.Email;

/// <summary>An emailed two-step verification code, for signing in, turning email codes on or confirming a change.</summary>
internal static class VerificationCodeEmail
{
    public static EmailMessage Compose(User user, string code, TimeSpan validFor)
    {
        var minutes = (int)validFor.TotalMinutes;
        var name = user.Name.Value;

        var text = $"""
            Hi {name},

            Your Vaultly verification code is {code}. It works for {minutes} minutes.

            Didn't ask for a code? Someone may know your password. Change it from the sign-in page.
            """;

        var html = $"""
            <p>Hi {WebUtility.HtmlEncode(name)},</p>
            <p>Your Vaultly verification code is <strong style="font-size:1.25em;letter-spacing:0.15em">{code}</strong>. It works for {minutes} minutes.</p>
            <p>Didn't ask for a code? Someone may know your password. Change it from the sign-in page.</p>
            """;

        // The subject is logged, so it never carries the code.
        return new EmailMessage(user.Email, "Your Vaultly verification code", text, html);
    }
}
