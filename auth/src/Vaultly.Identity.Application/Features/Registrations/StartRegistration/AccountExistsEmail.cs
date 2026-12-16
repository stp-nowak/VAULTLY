using System.Net;

using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.Registrations.StartRegistration;

internal static class AccountExistsEmail
{
    public static EmailMessage Compose(User user, Uri signInLink, Uri forgotPasswordLink)
    {
        var name = user.Name.Value;

        var text = $"""
            Hi {name},

            Someone tried to create a Vaultly account with this email, but you already have one. Sign in instead:

            {signInLink.AbsoluteUri}

            Forgot your password? Choose a new one here:

            {forgotPasswordLink.AbsoluteUri}

            Didn't try to create an account? Ignore this email: nothing has changed.
            """;

        var html = $"""
            <p>Hi {WebUtility.HtmlEncode(name)},</p>
            <p>Someone tried to create a Vaultly account with this email, but you already have one. <a href="{WebUtility.HtmlEncode(signInLink.AbsoluteUri)}">Sign in instead</a>.</p>
            <p>Forgot your password? <a href="{WebUtility.HtmlEncode(forgotPasswordLink.AbsoluteUri)}">Choose a new one</a>.</p>
            <p>Didn't try to create an account? Ignore this email: nothing has changed.</p>
            """;

        return new EmailMessage(user.Email, "You already have a Vaultly account", text, html);
    }
}
