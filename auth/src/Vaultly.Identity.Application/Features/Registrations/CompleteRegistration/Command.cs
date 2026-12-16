using Vaultly.Core.Messaging;

namespace Vaultly.Identity.Application.Features.Registrations.CompleteRegistration;

/// <summary>
/// Creates the account of an emailed registration link with a verified email, a name and a password, and signs it in
/// to the sign-in the registration started from while that is still open. Throws
/// <see cref="Domain.Registrations.RegistrationLinkInvalidException"/> when the link is no longer valid.
/// </summary>
public sealed record CompleteRegistrationCommand(
    string Token,
    string Name,
    string Password,
    string? UserAgent,
    string? IpAddress,
    string? DeviceToken = null) : ICommand<CompletedRegistration>
{
    public override string ToString() => nameof(CompleteRegistrationCommand);
}
