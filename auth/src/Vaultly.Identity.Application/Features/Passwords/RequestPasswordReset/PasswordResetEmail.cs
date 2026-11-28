using System.Net;

using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.Passwords.RequestPasswordReset;

internal static class PasswordResetEmail
{
    public static EmailMessage Compose(User user, Uri resetLink, Uri cancelLink, TimeSpan validFor)
    {
        var minutes = (int)validFor.TotalMinutes;
        var name = user.Name.Value;

        var text = $"""
            Hi {name},

            Someone asked to reset the password of your Vaultly account. To choose a new password, open this link within {minutes} minutes:

            {resetLink.AbsoluteUri}

            Didn't ask for this? Your password hasn't changed. Cancel the link so nobody else can use it:

            {cancelLink.AbsoluteUri}
            """;

        var html = $"""
            <p>Hi {WebUtility.HtmlEncode(name)},</p>
            <p>Someone asked to reset the password of your Vaultly account. To choose a new password, open this link within {minutes} minutes:</p>
            <p><a href="{WebUtility.HtmlEncode(resetLink.AbsoluteUri)}">Reset your password</a></p>
            <p>Didn't ask for this? Your password hasn't changed. <a href="{WebUtility.HtmlEncode(cancelLink.AbsoluteUri)}">Cancel the link</a> so nobody else can use it.</p>
            """;

        return new EmailMessage(user.Email, "Reset your Vaultly password", text, html);
    }
}
