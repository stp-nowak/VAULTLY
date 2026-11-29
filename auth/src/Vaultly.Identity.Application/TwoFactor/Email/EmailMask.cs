using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.TwoFactor.Email;

/// <summary>Shows enough of an address to recognise it, e.g. <c>a***@example.com</c>.</summary>
public static class EmailMask
{
    public static string Hide(EmailAddress email)
    {
        var at = email.Value.LastIndexOf('@');
        return at <= 0 ? "***" : $"{email.Value[0]}***{email.Value[at..]}";
    }
}
