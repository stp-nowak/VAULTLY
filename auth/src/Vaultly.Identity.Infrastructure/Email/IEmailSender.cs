using Vaultly.Identity.Application.Email;

namespace Vaultly.Identity.Infrastructure.Email;

internal interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
