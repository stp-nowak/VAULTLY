using System.Net;

using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Features.TwoFactorSettings;

/// <summary>Tells the account's owner that their two-step verification changed, in case it was not them.</summary>
internal static class TwoFactorChangedEmail
{
    public static EmailMessage Compose(User user, string change)
    {
        var name = user.Name.Value;

        var text = $"""
            Hi {name},

            {change}

            Wasn't you? Change your password from the sign-in page and check your two-step verification in Settings.
            """;

        var html = $"""
            <p>Hi {WebUtility.HtmlEncode(name)},</p>
            <p>{WebUtility.HtmlEncode(change)}</p>
            <p>Wasn't you? Change your password from the sign-in page and check your two-step verification in Settings.</p>
            """;

        return new EmailMessage(user.Email, "Your Vaultly two-step verification changed", text, html);
    }

    public static EmailMessage MethodTurnedOn(User user)
        => Compose(user, "A two-step verification method was turned on for your Vaultly account.");

    public static EmailMessage MethodTurnedOff(User user)
        => Compose(user, "A two-step verification method was turned off for your Vaultly account.");

    public static EmailMessage RecoveryCodesReplaced(User user)
        => Compose(user, "New recovery codes were created for your Vaultly account. The old ones no longer work.");
}
