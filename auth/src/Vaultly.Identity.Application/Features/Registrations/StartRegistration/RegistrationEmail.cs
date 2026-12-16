using System.Net;

using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.Registrations.StartRegistration;

internal static class RegistrationEmail
{
    public static EmailMessage Compose(EmailAddress to, Uri link, TimeSpan validFor)
    {
        var minutes = (int)validFor.TotalMinutes;

        var text = $"""
            Hi,

            To finish creating your Vaultly account, open this link within {minutes} minutes and choose your password:

            {link.AbsoluteUri}

            Didn't ask for this? Ignore this email: no account is created without the link.
            """;

        var html = $"""
            <p>Hi,</p>
            <p>To finish creating your Vaultly account, open this link within {minutes} minutes and choose your password:</p>
            <p><a href="{WebUtility.HtmlEncode(link.AbsoluteUri)}">Finish creating your account</a></p>
            <p>Didn't ask for this? Ignore this email: no account is created without the link.</p>
            """;

        return new EmailMessage(to, "Finish creating your Vaultly account", text, html);
    }
}
