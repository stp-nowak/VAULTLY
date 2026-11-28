using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.Email;

/// <summary>An email to one recipient. Bodies may hold secrets such as reset links: never log them.</summary>
public sealed record EmailMessage(EmailAddress To, string Subject, string TextBody, string HtmlBody)
{
    public override string ToString() => $"{nameof(EmailMessage)} {{ Subject = {Subject} }}";
}
