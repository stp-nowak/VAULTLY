using Vaultly.Core.Messaging;

namespace Vaultly.Identity.Application.Features.Registrations.GetRegistration;

/// <summary>The registration an emailed link finishes, or null when the link is no longer valid.</summary>
public sealed record GetRegistrationQuery(string Token) : IQuery<RegistrationDto?>
{
    public override string ToString() => nameof(GetRegistrationQuery);
}
