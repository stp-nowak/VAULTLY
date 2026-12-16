# Vaultly Auth (Identity service)

Standalone OAuth 2.0 / OIDC authorization server, Keycloak-style: registered clients redirect the browser to
`/authorize`, the user signs in on the service's **own login UI** (`./web`, React), an SSO session cookie lets later
sign-ins skip the login page, and clients exchange codes for tokens server-to-server. Google is the identity provider.
Client-facing flow: `./docs/auth-flow.md`. Login UI guidance: `./web/AGENTS.md`.

## Independence
- This service is **completely separate** from the gateway and the domain services: own solution
  (`src/Vaultly.Auth.slnx`), own database, own deployment. Its DDD building blocks (`AggregateRoot`, `DomainEvent`,
  `DomainException`, `IUnitOfWork`) come from `Vaultly.Core` (`../core`), like every domain service's, together with
  its CQRS markers (`Vaultly.Core.Messaging`), `WireNames` and `Vaultly.Core.Persistence` (unit of work, migrations);
  the Docker image gets `core/src` as the named build context `core`.
- Never add a shared file or shared database, or a project reference to/from another service other than to
  `Vaultly.Core` and `PublicTypes`/`ApiContracts` below.
  Integration with other services happens only through:
  - JWTs validated by consumers via `/.well-known/jwks.json` (today only the gateway; services get its tokens),
  - the `Vaultly.Identity.PublicTypes` project: token claim names (`IdentityClaims`) and `UserRole`, referenced by
    the gateway and `./core`. The domain uses the same `UserRole`, so there is one enum. A change here (e.g. a new
    role) changes every consumer: build and test them in the same change,
  - the `Vaultly.Identity.ApiContracts` project: request/response models of `/token`, `/revoke`, `/sessions` and
    `/account/two-factor` (`TokenRequestFields`, `GrantType`, `TokenResponse`, `SessionsResponse`,
    `TwoFactorStatusResponse`, …) for API clients such as the web API.
    The endpoints serialize these very types, so a change here is a change of the API. `PublicTypes` holds shared
    types, not HTTP payloads,
  - both reference no other project, so other services can depend on them without ever creating a cycle,
  - integration events on the message bus (planned).

- The API never serves the login UI (no static files, no `index.html` fallback). `./web` is hosted by its own web
  server (nginx image), which proxies the API paths so UI and API share one origin; the API only knows the UI's
  URL for redirects (`Identity:LoginUiBaseUrl`, empty = same origin as `Identity:PublicBaseUrl`).

## Commands
- from `auth/src`: `dotnet build Vaultly.Auth.slnx` — build
- from `auth/src`: `dotnet test Vaultly.Auth.slnx` — run tests
- Local config: `src/Vaultly.Identity.Api/.env.example` → `.env` (overrides `appsettings*.json`, keys like `Identity__Issuer`).
- Login UI: `pnpm --filter @vaultly/auth-web dev` (http://localhost:5174, proxies API paths to http://localhost:5096).
- Docker: `docker compose -f auth/docker-compose.yml up --build` (from the repo root) — API (5096), login UI (5174),
  Postgres (5432) and Mailpit, which catches the service's emails (inbox http://localhost:8025, SMTP 1025; from the
  IDE the Development settings send to it); only the database: add `-d identity-db`. Images: `src/Dockerfile` (API), `web/Dockerfile`
  (nginx + login UI). Google credentials: `.env.example` → `.env` next to the compose file.
- Database schema = EF Core migrations in `src/Vaultly.Identity.Infrastructure/Persistence/Migrations`. After a model
  change, from `auth/src`:
  `dotnet ef migrations add <Name> --project Vaultly.Identity.Infrastructure --startup-project Vaultly.Identity.Infrastructure --output-dir Persistence/Migrations`
  (a test fails while the model and migrations differ). `Database:MigrateOnStartup` applies them on startup — on in
  Development, off otherwise.

## Endpoints
| Endpoint | Purpose |
|---|---|
| `GET /authorize` | Authorization code + PKCE (S256 only, `state` required). Silent sign-in with an active SSO cookie, otherwise redirect to the login UI `/login?request=<id>` |
| `GET /api/authorization-requests/{id}` | Login UI data: client name, status, providers, `passwordSignIn`, `captchaSiteKey` |
| `POST /api/authorization-requests/{id}/password-sign-in` | Email + password sign-in for a pending request (`X-CSRF: 1`, rate-limited per client address); sets the `vaultly_sso` cookie and returns `{ redirectUrl }`, or for a user with two-step verification `{ "twoFactorRequired": true }` with the `vaultly_2fa` cookie; errors `{ error }`: `invalid_credentials`, `weak_password`, `invalid_input`, `request_expired`, `sign_in_method_disabled` (403), 429 |
| `POST /api/authorization-requests/{id}/registration` | `{ email, captchaToken }` → 202 whether or not the email has an account (`X-CSRF: 1`, rate-limited); emails a registration link, or "you already have an account"; errors `captcha_failed`, `invalid_input`, `request_expired`, `sign_in_method_disabled` (403), 429 |
| `POST /api/registrations/lookup`, `POST /api/registrations/completion` | `{ token }` → `{ email }`; `{ token, name, password }` → creates the user with a verified email and returns `{ redirectUrl }` with the SSO (and device) cookie, or `{ redirectUrl: null }` when the sign-in it started from is over; errors `registration_link_invalid`, `weak_password`, `invalid_input`, `sign_in_method_disabled` (403), 429 |
| `POST /api/authorization-requests/{id}/two-factor` | Opens the two-factor step (`vaultly_2fa` cookie, `X-CSRF: 1`, rate-limited): a trusted browser gets `{ redirectUrl }` + SSO cookie, otherwise the default method's step starts and `{ methods, defaultMethod, activeMethod, prompt, resendAvailableAt, recoveryCodes }` returns |
| `POST …/two-factor/methods/{method}`, `…/methods/{method}/resend` | Switch to another of the user's methods (keeps a code already sent) / send a new code; same challenge body |
| `POST …/two-factor/verify`, `…/two-factor/recovery-code` | `{ code, trustDevice }` → `{ redirectUrl }` + SSO and device cookies; errors `invalid_code`, `challenge_expired` (cookie cleared), `resend_too_soon`, `two_factor_method_not_enabled`, `request_expired`, 429 |
| `POST /api/password-reset/requests` | `{ email, request? }` → 202 whether or not the account exists (`X-CSRF: 1`, rate-limited); emails a reset link and a cancel link; errors `invalid_input`, `sign_in_method_disabled` (403), 429 |
| `POST /api/password-reset`, `POST /api/password-reset/cancellation` | `{ token, password }` → 204, sets the password and ends every session; errors `reset_link_invalid`, `weak_password`, `sign_in_method_disabled` (403). `{ token }` → always 204, invalidates the link |
| `GET /{provider}/authorize?request=<id>`, `GET /{provider}/callback` | External provider login; the callback sets the `vaultly_sso` cookie and redirects to the client with `code` + `state`, or for a user with two-step verification sets `vaultly_2fa` and redirects to the login UI `/two-factor?request=<id>` |
| `POST /token` | Form-encoded; `authorization_code` (code, `code_verifier`, `redirect_uri`) and `refresh_token` grants; client auth `client_secret_post` or `client_secret_basic`; refresh token in the body |
| `POST /revoke` | RFC 7009 refresh-token revocation (ends the session) |
| `GET /logout` | Ends the SSO session; redirects to a registered `post_logout_redirect_uri` or the UI `/logged-out` |
| `GET/DELETE /sessions` | User's active sessions — not revoked, SSO or a refresh token still valid (bearer access token) |
| `GET /account/two-factor`, `POST …/methods/{method}/setup` (`…/setup/restart`), `…/methods/{method}/confirm`, `PUT …/default` | Two-step verification settings (bearer): status (`availableMethods`, `enabledMethods`, `defaultMethod`, `recoveryCodesLeft`, `recoveryCodesMethod`); turning a method on (prompt, then `{ code }` → `{ recoveryCodes }` once); the default method. Payloads are `ApiContracts` types; refusals `{ error }` (400): `invalid_code`, `expired`, `too_many_attempts`, `resend_too_soon`, `method_not_enabled`, `method_already_enabled`, `invalid_input` |
| `POST /account/two-factor/confirmation`, `…/confirmation/methods/{method}` (`…/resend`), `POST …/methods/{method}/disable`, `POST …/recovery-codes` | Confirming a change with a code of the session's `TwoFactorConfirmation` (`{ code, isRecoveryCode }`): turning a method off (forgets trusted browsers) and new recovery codes (`{ codes }`, shown once) |
| `GET /api/admin/sign-in` | Admin console sign-in (navigation): straight to the console with an active SSO session, otherwise via the login UI |
| `GET /api/admin/me`, `GET /api/admin/users?search&page&pageSize`, `PUT /api/admin/users/{id}/role` | Admin console API: `vaultly_sso` cookie + `X-CSRF: 1`; 401 without a session, 403 without the admin role, 409 `last_admin` |
| `GET /api/admin/sign-in-settings`, `PUT /api/admin/sign-in-settings/methods/{method}` | Sign-in methods with `isConfigured` / `isEnabled`; switching one on or off (`{ "enabled": bool }`), 409 `last_sign_in_method` |
| `/.well-known/openid-configuration`, `/.well-known/jwks.json` | Discovery and signing keys |

Clients are registered in `Identity:Clients` (id, secret, display name, redirect and post-logout URIs; exact or
`…/*` prefix). Secrets only via environment/secret store. Protocol errors never redirect to an unvalidated URI.

Users have a role, `user` or `admin`. Admins use the admin console (login UI `/admin`), which is not an OAuth client:
it is signed in through an `AuthorizationRequest` for `ConsoleClient` (no state, no PKCE, no code issued) and then
uses the SSO cookie. The first admin comes from `Identity:BootstrapAdmin:Email` while no admin exists; role changes
go through `RoleAssignment`, which keeps at least one admin.

Sign-in methods (external providers, later email + password) are *configured* by the deployment
(`IExternalOAuthProvider.IsConfigured`, e.g. Google with a client id) and *enabled* by admins at runtime
(`SignInSettings`, one row, stores only the disabled methods). A method is usable only when both hold
(`SignInMethodGuard` on provider start and callback, the login UI's provider list); the last configured, enabled
method cannot be switched off. `SignInMethodCatalog` lists every known method.

Email + password is built in (always configured, admins can switch it off). Passwords (12–128 characters) are hashed
with ASP.NET Core Identity's `PasswordHasher` behind `IPasswordHasher`; never log them (`Password.ToString()` hides
the value, the commands redact it). A failed sign-in never tells whether the account exists: unknown email, account
without a password and a paused source all answer `invalid_credentials` after the same hashing work. The hash lives
in its own `UserPasswords` table (`PasswordCredential`, owned by `User`). Wrong passwords are counted per account and
source (`SignInThrottle`, own table): a browser that signed in with the password before is a `KnownDevice`
(`vaultly_device` cookie, hash only, a new token for every newly known browser, never one the request sent), any
other is told apart by its client address; five in a row pause only that source for 15 minutes, so nobody can lock
the owner out of their known browser. The client address comes from `X-Forwarded-For` of trusted proxies only
(`ForwardedHeaders:KnownNetworks`, loopback always). Password accounts created before registration links existed
may be unverified; when a provider with a verified email later signs in to such an account, its password is removed
and its sessions ended (the registrant may not own the email).

Registration by emailed link: `/register` takes only the email. A `Registration` aggregate (own table) per emailed
link stores the email, the authorization request it started from and only the token hash; it is valid for
`Identity:RegistrationTtlMinutes` (30) and keeps that request open as long, works once, and an email has at most one
pending link (a new one cancels the previous; at most one mail per minute per email). Starting one never reveals
whether the email has an account: such an email gets "you already have an account" with sign-in and reset links, and
a `Registration` is stored all the same (completing it fails because the email is taken). Completing it creates the
user with a verified email and signs it in to the stored request while that is still pending.

Password reset: a `PasswordReset` aggregate (own table) per emailed link stores only the token hash; it is valid for
`Identity:PasswordResetTtlMinutes` (30), works once, and a user has at most one pending link (a new one cancels the
previous; at most one mail per minute per account). Requesting one never reveals whether the account exists. Using it
sets the password (also a first one for a provider-only account), verifies the email, clears paused sign-in sources and ends
every session. The email also links to cancelling the link (`/cancel-password-reset`, cancels only on a button press
because mail scanners open links). Emails go through `IEmailQueue`: an in-memory queue drained by a background
service that sends over SMTP (`Smtp:*`, empty host = not sent, logged), so requests never wait for the mail server.
The service sends its own security emails; app notifications belong in a separate notifications service fed by
integration events, never reset links (secrets do not travel over the bus).

Two-step verification is opt-in per user, set up in the web app's Settings (`Features/TwoFactorSettings`). Every first step (password, provider)
goes through `SignInGate` (`Application/SignIn`): without two-factor methods, or from a browser the user trusts
(`KnownDevice.TwoFactorTrustedUntil`, `Identity:TwoFactorTrustDays`), it finishes the sign-in; otherwise it issues a
`TwoFactorChallenge` (own table, hash of the `vaultly_2fa` token, `Identity:TwoFactorChallengeTtlMinutes`, locked after
5 wrong codes) and no session exists until a code passes (`Features/TwoFactorSignIn`). **Methods are plug-ins:** one
`TwoFactorMethod` value and one `ITwoFactorMethodProvider` each (`Application/TwoFactor`; `EmailCodeProvider` there,
`AuthenticatorProvider` in Infrastructure), registered with `AddTwoFactorMethod<T>()`. Nothing else may switch on the
method: steps are described by a generic `TwoFactorPrompt` kind and method data is provider state encrypted with
Data Protection (`ISecretProtector`, key ring in the `DataProtectionKeys` table). Recovery codes (from methods with
`IssuesRecoveryCodes`) are stored hashed. Turning a method on goes through a `TwoFactorSetup` (the provider's
`StartSetupAsync`/`CheckSetup`; the code proves the method works); turning one off and new recovery codes need a
code in a `TwoFactorConfirmation` of the caller's session (locked after 5 wrong codes, which blocks new ones in that
session until it expires). Sessions that passed the step get `amr` `mfa`. A password reset forgets
every trusted browser of the account.

Registration is guarded by Cloudflare Turnstile: `ICaptchaVerifier` (Application port) is implemented by
`TurnstileCaptchaVerifier` (`Captcha:*`; required, Development uses Cloudflare's always-pass test keys). Every failure,
including an unreachable Cloudflare, refuses the registration (`captcha_failed`).

## Structure

```
auth/
├── docs/                                   # Client-facing documentation
├── web/                                    # Login UI (React SPA, @vaultly/auth-web) — hosted by its own web server, never by the API
└── src/
    ├── Vaultly.Auth.slnx
    ├── Vaultly.Identity.PublicTypes/       # referenced by other services: IdentityClaims, UserRole
    ├── Vaultly.Identity.ApiContracts/      # referenced by API clients: token/revoke/sessions models, GrantType
    ├── Vaultly.Identity.Domain/            # Tactical DDD, one folder per aggregate (its entities, value objects,
    │   │                                   #   events, exceptions, repository port; one type per file):
    │   ├── Users/                          #   User, EmailAddress, PersonName; ExternalIdentities/, Passwords/
    │   │                                   #   (PasswordCredential), Roles/ (RoleAssignment keeps one admin),
    │   │                                   #   TwoFactor/ (TwoFactorMethod, TwoFactorCredential, RecoveryCode)
    │   ├── Sessions/                       #   Session + SSO, token hashes; RefreshTokens/, AuthCodes/ (bound to client/PKCE)
    │   ├── AuthorizationRequests/          #   AuthorizationRequest for a client or the console; Clients/ (ClientId,
    │   │                                   #   RedirectUri, ClientState, CodeChallenge, ConsoleClient)
    │   ├── OAuthStates/                    #   OAuthState, CodeVerifier, Nonce
    │   ├── SignInMethods/                  #   SignInSettings, SignInMethod, ProviderId
    │   ├── PasswordResets/                 #   PasswordReset (emailed reset link, token hash only)
    │   ├── Registrations/                  #   Registration (emailed link that creates an account, token hash only)
    │   ├── KnownDevices/                   #   KnownDevice (browser that signed in with the password, cookie hash,
    │   │                                   #   trusted to skip two-step verification until)
    │   ├── TwoFactorChallenges/            #   TwoFactorChallenge (second step of one sign-in, steps per method)
    │   ├── TwoFactorSetups/                #   TwoFactorSetup (a method being turned on)
    │   ├── TwoFactorConfirmations/         #   TwoFactorConfirmation (code confirming a settings change)
    │   ├── SignInThrottles/                #   SignInThrottle, SignInSource (wrong passwords per account and source)
    │   └── InvalidValueException.cs        #   the only domain-wide type
    ├── Vaultly.Identity.Application/       # CQRS
    │   ├── Features/<Area>/<UseCase>/      #   Handler.cs + Command.cs or Query.cs (+ its DTOs):
    │   │                                   #   Authorization: StartAuthorization, GetAuthorizationRequest, ExchangeAuthCode,
    │   │                                   #     StartConsoleSignIn; ExternalLogin: StartExternalLogin, HandleOAuthCallback;
    │   │                                   #   Passwords: SignInWithPassword, RequestPasswordReset,
    │   │                                   #     ResetPassword, CancelPasswordReset; Registrations: StartRegistration,
    │   │                                   #     GetRegistration, CompleteRegistration; Sessions: GetSessions,
    │   │                                   #     RefreshSession, RevokeSession, RevokeToken, EndSession; Users: GetUsers,
    │   │                                   #     GetConsoleUser, AssignUserRole, EnsureBootstrapAdmin; SignInMethods:
    │   │                                   #     GetSignInSettings, SetSignInMethodEnabled; TwoFactorSignIn: the
    │   │                                   #     sign-in step; TwoFactorSettings: GetTwoFactorStatus,
    │   │                                   #     StartTwoFactorSetup, ConfirmTwoFactorSetup, ChooseDefaultTwoFactorMethod,
    │   │                                   #     StartTwoFactorConfirmation, DisableTwoFactorMethod, ReplaceRecoveryCodes
    │   │                                   #   Read ports sit with their queries: Features/Users/IUserReadService,
    │   │                                   #   Features/Sessions/GetSessions/ISessionReadService, …;
    │   │                                   #   Features/ExternalLogin/IExternalOAuthProvider
    │   ├── Security/                       #   ports for token generation and hashing, password hashing, JWT,
    │   │                                   #   one-time codes, secret protection, CAPTCHA
    │   ├── SignIn/                         #   SignInGate (session or two-factor challenge), known devices
    │   ├── TwoFactor/                      #   ITwoFactorMethodProvider, TwoFactorMethods, prompts; Email/ provider
    │   ├── Email/                          #   IEmailQueue port, EmailMessage
    │   ├── Models/  Options/  Common/       #   Models: results shared across areas (TokenResult, AuthCallbackResult);
    │   │                                   #   Common: ClientRegistry, OAuthProtocolException (RFC 6749 errors)
    ├── Vaultly.Identity.Infrastructure/    # by the Domain's concepts: Users/, Sessions/, AuthorizationRequests/,
    │                                       #   OAuthStates/, SignInMethods/, PasswordResets/, Registrations/, KnownDevices/,
    │                                       #   SignInThrottles/, TwoFactorChallenges/ (repository, read service, EF configuration);
    │                                       #   TwoFactor/ (AuthenticatorProvider, TOTP);
    │                                       #   Email/ (SMTP via MailKit, queue, background sender);
    │                                       #   ExternalLogin/ (Google client + options), Security/ (tokens, JWT,
    │                                       #   passwords); Persistence/ (DbContext, migrations)
    ├── Vaultly.Identity.Api/               # Minimal API → ISender; Program.cs is only the composition root
    │   ├── Endpoints/                      #   one static class per area with Map<Area>Endpoints (OAuth, Password, Registration,
    │   │                                   #   TwoFactorSignIn, TwoFactorSettings, Admin, Session, Discovery);
    │   │                                   #   IdentityEndpoints maps them all
    │   ├── Contracts/                      #   wire-only types of the login UI API: ApiError, SignInErrorCode
    │   ├── Http/                           #   HTTP plumbing: ApiJson, CsrfHeaderFilter, SsoCookie, claims, EndpointErrorHandler
    │   └── Configuration/                  #   .env loading, JWT signing key
    ├── Vaultly.Identity.Domain.Tests/
    └── Vaultly.Identity.Application.Tests/ # incl. CqrsConventionTests guarding CQRS rules
```

## Architecture rules: tactical DDD + CQRS
- Read and follow the `ddd` skill (`/.claude/skills/ddd/SKILL.md` at the repository root) for every new or refactored C# file.
- Dependency rule: `Domain → Vaultly.Core + PublicTypes`, `Application → Domain`, `Infrastructure → Application + Domain`,
  `Api → Application + Infrastructure` (composition root only).
- All invariants live in aggregates/value objects; handlers only orchestrate.
- Where code lives (Domain by aggregate, ports next to their users, no catch-all folders): `../core/AGENTS.md`.
  `Common/` and `Models/` here predate that rule; do not add to them, move a type out when touching it.
- **Commands** (`ICommand`/`ICommand<T>`): imperative names, load aggregates via repositories, persist via
  `IUnitOfWork`. Anything that writes state is a command.
- **Queries** (`IQuery<T>`): question names, read via read services (`AsNoTracking` projections),
  return DTOs, no side effects, never depend on repositories or `IUnitOfWork`.
- Use cases are grouped by feature: `Features/<Area>/<UseCase>/` holds `Handler.cs` and exactly one of
  `Command.cs` (write) or `Query.cs` (read), plus DTOs only that use case returns. File names do not repeat the use
  case; class names do (`RevokeSessionCommand`, `RevokeSessionHandler`), and the namespace follows the folders.
  Types several use cases of one area share sit in the area folder; types shared across areas in `Models/`.
- `CqrsConventionTests` (derived from `CqrsConventions` in `Vaultly.Core.Testing`) must stay green; extend the base
  in core rather than bypass it.
- Endpoints live in `Vaultly.Identity.Api/Endpoints/<Area>Endpoints.cs` as `internal static` handlers mapped by `Map<Area>Endpoints`
  (registered in `IdentityEndpoints`), never inline in `Program.cs`.

## C# Instructions
- Latest C# (currently C# 15), `net11.0`, nullable reference types enabled.
- Prefer primary constructors.
- Fixed option sets (roles, statuses, error codes, grant types) are enums, never strings. Their outside spelling is
  the `snake_case` member name: JSON via the global `JsonStringEnumConverter` (`ApiJson`, integers rejected), EF
  columns via `WireNameConverter`, claims and query strings via `WireNames` (both from `../core`). Renaming a member
  changes the wire contract and stored data.
- Comments: follow the root rule — minimal; `<summary>` only on public API types/members where it adds information;
  inline comments only for genuinely non-obvious reasons (protocol/security constraints, workarounds).
- Test-driven development; use the `test-writer` skill (NUnit + Moq).
- Always build and run tests after changes to service functionality.

## Logging and Security
- Log with Serilog.
- Never log raw auth codes, refresh tokens, password reset or registration tokens or links (email bodies), cookie values, OAuth client
  secrets, `Smtp:Password`, `Captcha:SecretKey`, CAPTCHA tokens, two-factor codes, recovery codes, authenticator
  secrets or any provider state, the Data Protection key ring, or `Identity:JwtPrivateKeyPem` contents from
  configuration. Email subjects are logged, so they never carry a code.
