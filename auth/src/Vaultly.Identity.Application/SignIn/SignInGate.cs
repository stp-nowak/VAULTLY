using Microsoft.Extensions.Options;

using Vaultly.Identity.Application.Common;
using Vaultly.Identity.Application.Models;
using Vaultly.Identity.Application.Options;
using Vaultly.Identity.Application.Security;
using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.KnownDevices;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.TwoFactorChallenges;
using Vaultly.Identity.Domain.Users;

namespace Vaultly.Identity.Application.SignIn;

/// <summary>
/// The one place a sign-in turns into a session. After the first step it either finishes the sign-in or, for a user
/// with two-factor sign-in on and an untrusted browser, issues a challenge instead.
/// </summary>
public sealed class SignInGate(
    ITwoFactorChallengeRepository challengeRepository,
    ISessionRepository sessionRepository,
    IKnownDeviceRepository knownDeviceRepository,
    ITokenGenerator tokenGenerator,
    ITokenHasher tokenHasher,
    IOptions<IdentityOptions> identityOptions)
{
    private const int ChallengeTokenBytes = 32;

    private readonly ITwoFactorChallengeRepository _challengeRepository = challengeRepository;
    private readonly ISessionRepository _sessionRepository = sessionRepository;
    private readonly IKnownDeviceRepository _knownDeviceRepository = knownDeviceRepository;
    private readonly ITokenGenerator _tokenGenerator = tokenGenerator;
    private readonly ITokenHasher _tokenHasher = tokenHasher;
    private readonly IdentityOptions _identityOptions = identityOptions.Value;

    public SignInResult Continue(
        User user,
        AuthorizationRequest request,
        AuthMethod authMethod,
        SignInContext context,
        KnownDevice? knownDevice,
        DeviceHandling device,
        DateTimeOffset now)
    {
        if (!user.HasTwoFactor || knownDevice?.IsTrustedForTwoFactor(now) == true)
        {
            return new SignInCompleted(Complete(user.Id, request, authMethod, context, knownDevice, device, secondFactorVerified: false, now));
        }

        var token = _tokenGenerator.GenerateToken(ChallengeTokenBytes);
        var expiresAt = now.AddMinutes(_identityOptions.TwoFactorChallengeTtlMinutes);
        request.KeepOpenUntil(expiresAt, now);
        _challengeRepository.Add(TwoFactorChallenge.Issue(
            user.Id, request.Id, authMethod, new TokenHash(_tokenHasher.HashToken(token)), now, expiresAt));
        return new TwoFactorRequired(request.Id.Value, token, expiresAt);
    }

    public AuthCallbackResult Complete(
        UserId userId,
        AuthorizationRequest request,
        AuthMethod authMethod,
        SignInContext context,
        KnownDevice? knownDevice,
        DeviceHandling device,
        bool secondFactorVerified,
        DateTimeOffset now)
    {
        var started = SsoSessions.Start(
            userId, authMethod, context.UserAgent, context.IpAddress, _tokenGenerator, _tokenHasher, _identityOptions, now, secondFactorVerified);
        _sessionRepository.Add(started.Session);
        var redirectUrl = SignInCompletion.Complete(request, started.Session, _tokenGenerator, _tokenHasher, _identityOptions, now);

        var deviceToken = device == DeviceHandling.Ignore ? null : RememberDevice(userId, context, knownDevice, device, now);
        return new AuthCallbackResult(redirectUrl, started.SsoToken, started.ExpiresAt, deviceToken);
    }

    private string RememberDevice(UserId userId, SignInContext context, KnownDevice? knownDevice, DeviceHandling device, DateTimeOffset now)
    {
        var remembered = DeviceRecognition.Remember(
            _knownDeviceRepository, _tokenGenerator, _tokenHasher, userId, knownDevice, context.DeviceToken, now);
        if (device == DeviceHandling.RememberAndTrust)
        {
            remembered.Device.TrustForTwoFactor(now.AddDays(_identityOptions.TwoFactorTrustDays));
        }

        return remembered.Token;
    }
}
