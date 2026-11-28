namespace Vaultly.Identity.Application.Email;

/// <summary>
/// Sends emails in the background, so a request never waits for the mail server and its timing does not depend on
/// whether a mail was sent.
/// </summary>
public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}
