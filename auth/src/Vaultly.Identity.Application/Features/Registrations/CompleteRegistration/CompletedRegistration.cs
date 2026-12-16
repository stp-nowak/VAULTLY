using Vaultly.Identity.Application.Models;

namespace Vaultly.Identity.Application.Features.Registrations.CompleteRegistration;

/// <summary>A created account; <see cref="SignIn"/> is null when its sign-in had expired or finished meanwhile.</summary>
public sealed record CompletedRegistration(AuthCallbackResult? SignIn);
