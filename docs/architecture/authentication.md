# Authentication & authorization flow

How a user signs in to Vaultly, how requests are authorized, and how sign-out works — end to end across the web
app, its backend-for-frontend, the auth service and Google. Client-integration details of the auth service live in
[`auth/docs/auth-flow.md`](../../auth/docs/auth-flow.md).

**In one sentence:** the browser only ever holds HttpOnly cookies; the web API (BFF) is a confidential OIDC client
that keeps the tokens in Redis; the auth service is a Keycloak-style authorization server with its own login UI and
an SSO session.

## Participants

```mermaid
flowchart LR
    subgraph Browser
        SPA["Web SPA<br/>web/src/web"]
        AUI["Auth UI<br/>auth/web"]
    end

    subgraph WebApp["Web app origin (app.vaultly.local)"]
        BFF["Web API (BFF)<br/>web/src/api"]
        Redis[("Redis<br/>tokens per session")]
    end

    subgraph AuthOrigin["Auth origin (identity.vaultly.local)"]
        AUTH["Auth service<br/>auth/src"]
        ADB[("Identity DB")]
    end

    Google["Google<br/>(identity provider)"]
    GW["API gateway<br/>gateway/"]
    SVC["Domain services<br/>(Accounts, Budgets, …)"]

    SPA -- "same-origin /api/* + X-CSRF<br/>cookie: vaultly-session" --> BFF
    BFF --> Redis
    BFF -- "/token, /revoke (client secret)<br/>/sessions, /account/two-factor (bearer)" --> AUTH
    BFF -- "Bearer access token" --> GW
    GW -- "Bearer internal token<br/>(aud = that service)" --> SVC
    AUI -- "/api/authorization-requests" --> AUTH
    AUTH --> ADB
    AUTH <-- "OAuth 2.0 + PKCE" --> Google
    GW -. "validates access token via JWKS" .-> AUTH
    SVC -. "validate internal token via JWKS" .-> GW
```

| Participant | Where | Responsibility |
|---|---|---|
| Web SPA | `web/src/web` | The app and its public landing page. Calls only same-origin `/api/*`. No sign-in screen, no tokens; sign-in starts only when the user clicks "Log in". |
| Web API (BFF) | `web/src/api` | Confidential OIDC client `vaultly-web`. Owns the browser session, stores tokens in Redis, forwards API calls to the gateway with the access token. |
| Auth service | `auth/src` | OAuth 2.0 / OIDC authorization server: `/authorize`, `/token`, `/revoke`, `/logout`, SSO session, JWT signing. |
| Auth UI | `auth/web` | The auth service's own login pages (`/login`, `/register`, `/complete-registration`, `/forgot-password`, `/reset-password`, `/cancel-password-reset`, `/error`, `/logged-out`) and admin console (`/admin`), hosted by their own web server, which proxies the auth API paths. |
| Google | – | Identity provider used by the auth service. |
| API gateway | `gateway/` | Single entry to the domain services: validates the auth service's access tokens, routes by path, replaces the access token with a short-lived internal token for the one service it calls. |
| Domain services | one folder each | Business APIs; accept only internal tokens the gateway issued for them (`Vaultly.Core.Authentication`). |

## What is stored where

| Item | Lives in | Properties |
|---|---|---|
| `vaultly-session` cookie | Browser, web origin | HttpOnly, Secure, `SameSite=Strict`, random 256-bit id (`__Host-` prefix outside dev) |
| `vaultly-login` cookie | Browser, web origin | HttpOnly, Secure, `SameSite=Lax`, encrypted: `state`, PKCE `code_verifier`, `returnUrl`; 10 min |
| Access + refresh token | Redis (BFF) | Key = SHA-256 of the session id, value encrypted with ASP.NET Data Protection; expires with the refresh token |
| `vaultly_sso` cookie | Browser, auth origin | HttpOnly, Secure, `SameSite=Lax`, random SSO token; only its hash is stored |
| `vaultly_device` cookie | Browser, auth origin | HttpOnly, Secure, `SameSite=Strict`, path `/api/authorization-requests`, 1 year; random token marking a browser that signed in with a password; only its hash is stored |
| `AuthorizationRequest` | Identity DB | Client, redirect URI, client `state`, PKCE challenge; 10 min |
| `Session` | Identity DB | User sign-in = SSO session (12 h), owns auth codes and refresh tokens |
| `AuthCode` | Identity DB | Hashed, single use, 2 min, bound to client + redirect URI + PKCE challenge |
| `RefreshToken` | Identity DB | Hashed, rotated on every use, 30 days |
| Access token | JWT (RS256) | 15 min, claims `sub` (user), `sid` (session), `role` (`user` or `admin`), `email`, `name`, `amr`; `aud` `vaultly.api`; validated by the gateway with the auth service's `/.well-known/jwks.json`. Claim names and roles: `Vaultly.Identity.PublicTypes` |
| Internal token | JWT (RS256), never leaves the server side | Issued by the gateway per forwarded request: `iss` gateway, `aud` = the called service, only `sub`, `sid`, `role`; at most 5 min and never past the access token's expiry; validated with the gateway's `/.well-known/jwks.json` |
| User role | Identity DB | `user` (default) or `admin`; admins use the admin console. At least one admin always remains |
| Password | Identity DB | Only a salted PBKDF2 hash and when it was set, in its own `UserPasswords` table (1:1 with the user) |
| Known device | Identity DB | `KnownDevices`: user, hash of the device cookie, created and last used, trusted to skip two-step verification until |
| Sign-in throttle | Identity DB | `SignInThrottles`: per account and source (a known device, or else the client address): wrong passwords in a row and the end of a pause |
| `PasswordReset` | Identity DB | Emailed reset link: user, SHA-256 hash of the token, issued/expires (30 min), used or cancelled time. Only the newest pending link of a user works |
| `vaultly_2fa` cookie | Browser, auth origin | HttpOnly, Secure, `SameSite=Lax`, path `/api/authorization-requests`, 10 min; random token of the two-factor step of one sign-in; only its hash is stored |
| Two-factor methods | Identity DB | `UserTwoFactorCredentials`: method, enabled at, provider state encrypted with Data Protection; `Users.DefaultTwoFactorMethod` |
| Recovery codes | Identity DB | `UserRecoveryCodes`: SHA-256 hash, used at |
| `TwoFactorChallenge` | Identity DB | Second step of one sign-in: user, authorization request, first method, hash of the `vaultly_2fa` token, steps per method (encrypted state, resend time), wrong codes; 10 min |
| `TwoFactorSetup` | Identity DB | A method being turned on: user, method, encrypted provider state (new key or emailed code), resend time, wrong codes; one per user and method, 10 min |
| `TwoFactorConfirmation` | Identity DB | Code step confirming a settings change: user, session, steps per method, wrong codes, used at; 10 min |
| Data Protection keys | Identity DB | `DataProtectionKeys`: the key ring encrypting two-factor state |
| Sign-in settings | Identity DB | One row listing the sign-in methods admins switched off; every other method is on |

## 1. First sign-in

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant SPA as Web SPA
    participant BFF as Web API (BFF)
    participant R as Redis
    participant A as Auth service
    participant UI as Auth UI
    participant G as Google

    U->>SPA: open /
    SPA->>BFF: GET /api/auth/user
    BFF-->>SPA: 401 (no session)
    SPA-->>U: landing page with "Log in"
    U->>SPA: click "Log in"
    SPA->>BFF: full-page navigation GET /api/auth/login?returnUrl=/app
    Note over BFF: create state + PKCE code_verifier<br/>store them encrypted in cookie vaultly-login
    BFF-->>U: 302 to /authorize
    U->>A: GET /authorize?client_id=vaultly-web&redirect_uri&state&code_challenge (S256)
    Note over A: validate client and redirect_uri first<br/>no SSO cookie, so store AuthorizationRequest
    A-->>U: 302 to Auth UI /login?request=id
    U->>UI: GET /login?request=id
    UI->>A: GET /api/authorization-requests/id
    A-->>UI: client name, status pending, providers
    UI-->>U: "Sign in to Vaultly" + "Continue with Google"
    U->>A: GET /google/authorize?request=id
    Note over A: AuthorizationRequest must be pending<br/>create OAuthState (own PKCE + nonce for Google)
    A-->>U: 302 to Google
    U->>G: sign in and consent
    G-->>U: 302 to /google/callback?code&state
    U->>A: GET /google/callback
    A->>G: exchange code (PKCE)
    G-->>A: verified identity + nonce
    Note over A: find or create User, start Session with SSO token<br/>issue AuthCode bound to client, redirect_uri, challenge<br/>complete AuthorizationRequest
    A-->>U: Set-Cookie vaultly_sso, 302 to /api/auth/callback?code&state
    U->>BFF: GET /api/auth/callback?code&state
    Note over BFF: state must equal the one in vaultly-login<br/>(constant-time compare, cookie is consumed)
    BFF->>A: POST /token grant_type=authorization_code, code,<br/>code_verifier, redirect_uri, client_id, client_secret
    Note over A: authenticate client, consume code,<br/>check client + redirect_uri + PKCE
    A-->>BFF: access_token, refresh_token, expires_in, refresh_expires_in, user
    BFF->>R: store tokens under hash(new session id)
    BFF-->>U: Set-Cookie vaultly-session, 302 to /app
    U->>SPA: /app
    SPA->>BFF: GET /api/auth/user
    BFF-->>SPA: 200 user (no tokens)
```

The SPA never starts sign-in by itself. With a session, `/` opens `/app` straight away. Without one, `/` shows the
landing page and `/app` redirects to `/?returnUrl=<where the user was going>`; "Log in" then sends that local path as
`returnUrl`, so the user lands where they wanted to be.

The callback always comes back to `Auth:PublicOrigin`, and cookies belong to a host name, so `/api/auth/login` reached
under another host name for the same server (e.g. `127.0.0.1` instead of `localhost`) first redirects to itself under
`PublicOrigin` and only there writes `vaultly-login`; otherwise the callback would arrive without it (`invalid_state`).

## 2. Silent sign-in with an active SSO session

When the web session is gone (cookie expired, new tab after clearing it, another app) but the auth service still
has an active SSO session, the user sees the landing page, and after clicking "Log in" never sees a login page.

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant BFF as Web API (BFF)
    participant A as Auth service

    U->>BFF: GET /api/auth/login?returnUrl=/app
    BFF-->>U: 302 to /authorize (new state + PKCE)
    U->>A: GET /authorize (+ cookie vaultly_sso)
    Note over A: Session found by hash(SSO token)<br/>not revoked and before SsoExpiresAt<br/>issue AuthCode directly, no AuthorizationRequest
    A-->>U: 302 to /api/auth/callback?code&state
    U->>BFF: GET /api/auth/callback
    BFF->>A: POST /token (authorization_code)
    A-->>BFF: tokens
    BFF-->>U: Set-Cookie vaultly-session, 302 to /app
```

## 3. Calling APIs and refreshing tokens

```mermaid
sequenceDiagram
    autonumber
    participant SPA as Web SPA
    participant BFF as Web API (BFF)
    participant R as Redis
    participant A as Auth service
    participant G as API gateway
    participant S as Domain service

    SPA->>BFF: GET /api/budgets (cookie vaultly-session, X-CSRF: 1)
    Note over BFF: missing X-CSRF header gives 400
    BFF->>R: load session by hash(session id)
    R-->>BFF: tokens
    alt access token valid for more than 60 s
        Note over BFF: use it as is
    else about to expire, refresh accepted
        Note over BFF: per-session lock, re-read session
        BFF->>A: POST /token grant_type=refresh_token + client secret
        A-->>BFF: new access + rotated refresh token
        BFF->>R: save rotated tokens
    else about to expire, refresh rejected
        BFF->>A: POST /token grant_type=refresh_token + client secret
        A-->>BFF: 400 invalid_grant (expired, revoked or reused)
        BFF->>R: delete session
        BFF-->>SPA: 401 + clear cookie
        Note over SPA: route guard returns to the landing page<br/>("Log in" is silent if SSO is still active)
    end
    opt session still active
        BFF->>G: GET /budgets, Authorization: Bearer access token, no cookies
        Note over G: validate access token (issuer, audience, signature, expiry)<br/>route policy (signed in / admin / anonymous)<br/>401/403 as problem details, nothing forwarded
        G->>S: GET /budgets, Authorization: Bearer internal token (aud = budgets)
        Note over S: accept only the gateway's tokens for this service
        S-->>G: 200
        G-->>BFF: 200
        BFF-->>SPA: 200 (streamed through YARP)
    end
```

Reusing an already rotated refresh token is treated as theft: the auth service revokes the whole session.

The gateway never forwards the access token: a service only ever holds a token whose audience is that service, so a
leaked internal token is useless anywhere else and expires within minutes. Routes are configured in the gateway's
`ReverseProxy` section; the cluster id of a route is the service's name and its tokens' audience (e.g. `/accounts`
→ cluster `accounts`, so the browser's `/api/accounts` reaches the accounts service with `aud` `accounts`). A route without an
`AuthorizationPolicy` requires a signed-in user, `admin` requires the `admin` role, `anonymous` (for webhooks) lets
anyone through and the service verifies the request itself. Revoking a session takes effect at the gateway only
when the access token expires (at most 15 min); instant revocation is planned (session events → gateway).

## 4. Sign-out

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant SPA as Web SPA
    participant BFF as Web API (BFF)
    participant R as Redis
    participant A as Auth service
    participant UI as Auth UI

    U->>SPA: Sign out
    SPA->>BFF: POST /api/auth/logout (X-CSRF: 1)
    BFF->>A: POST /revoke token=refresh_token + client secret
    Note over A: revoke Session, its refresh tokens and SSO
    A-->>BFF: 200
    BFF->>R: delete session
    BFF-->>SPA: 200 logoutUrl, clear vaultly-session
    SPA->>A: full-page navigation GET /logout?client_id&post_logout_redirect_uri
    Note over A: end SSO session (idempotent), delete vaultly_sso<br/>post_logout_redirect_uri must be registered
    alt registered post-logout URI
        A-->>U: 302 to web app /
        U->>SPA: open the app with no session, so the landing page shows
    else not registered
        A-->>U: 302 to Auth UI /logged-out
        U->>UI: "You're signed out."
    end
```

Only the browser can send and clear the auth-domain SSO cookie, which is why sign-out ends with a navigation to the
auth service rather than a server-to-server call alone.

## 5. Admin console

The auth UI's `/admin` is the Identity service's own admin console (users and their roles). It is not an OAuth
client and holds no tokens: its API (`/api/admin/*`) is authenticated by the `vaultly_sso` cookie, and the user's role
is read from the database on every call, so revoking the session or the role takes effect at once.

```mermaid
sequenceDiagram
    autonumber
    actor U as Admin
    participant UI as Auth UI
    participant A as Auth service
    participant G as Google

    U->>UI: open /admin
    UI->>A: GET /api/admin/me (X-CSRF: 1)
    A-->>UI: 401 (no SSO session)
    UI->>A: full-page navigation GET /api/admin/sign-in
    alt active SSO session
        A-->>U: 302 to /admin
    else no SSO session
        Note over A: store an AuthorizationRequest for the console<br/>(no client state, no PKCE challenge)
        A-->>U: 302 to /login?request=id ("Sign in to Vaultly Admin")
        U->>A: GET /google/authorize?request=id
        A-->>U: 302 to Google, back to /google/callback
        U->>G: sign in
        Note over A: find or create User, start Session with SSO token<br/>complete the request without issuing a code
        A-->>U: Set-Cookie vaultly_sso, 302 to /admin
    end
    UI->>A: GET /api/admin/me (cookie vaultly_sso, X-CSRF: 1)
    alt role admin
        A-->>UI: 200 admin
        UI->>A: GET /api/admin/users, PUT /api/admin/users/{id}/role
    else other role
        A-->>UI: 403, the console shows "No access"
    end
```

The first admin comes from configuration: while no admin exists, startup makes the user with
`Identity:BootstrapAdmin:Email` an admin (creating the user when needed); that person then signs in with Google,
which must have verified the address. The last admin can never lose the role (`409 last_admin`). Signing out of the
console is the usual `GET /logout`.

### Sign-in methods

Admins switch sign-in methods on and off at runtime on the console's `/admin/sign-in-methods`
(`GET /api/admin/sign-in-settings`, `PUT /api/admin/sign-in-settings/methods/{method}`). A method can be used only when
the deployment is configured for it (Google: `Providers:Google:Enabled` and a client id) **and** admins have not switched it off.
A switched-off provider disappears from the login page, and `/{provider}/authorize` and `/{provider}/callback` refuse
it, so a sign-in started before the switch cannot finish. Existing sessions are not ended. The last configured,
enabled method cannot be switched off (`409 last_sign_in_method`), so nobody can be locked out.

## 6. Email and password

Email and password is built into the Identity service (always configured; admins can switch it off like any method).
The login page shows the form below the providers and links to `/register`. The sign-in form posts to the Identity
API from the login UI, which then navigates to the returned URL.

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant UI as Auth UI
    participant A as Auth service

    U->>UI: /login?request=id
    UI->>A: POST /api/authorization-requests/id/password-sign-in<br/>X-CSRF: 1, email + password
    Note over A: request must be pending, password sign-in enabled<br/>verify the user, start Session (amr password)<br/>issue AuthCode for a client, or nothing for the console
    A-->>UI: 200 redirectUrl, Set-Cookie vaultly_sso
    UI->>U: full-page navigation to redirectUrl<br/>(client callback with code + state, or /admin)
```

**Registration proves the email first.** `/register` asks only for the email; the account is created from the link
the Identity service emails to it, so every password account owns its email and nobody can create one for someone
else's address.

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant UI as Auth UI
    participant A as Auth service
    participant M as Mail server

    U->>UI: /register?request=id, enters email, solves CAPTCHA
    UI->>A: POST /api/authorization-requests/id/registration<br/>X-CSRF: 1, email + captchaToken
    Note over A: CAPTCHA, request pending, no link for this email in the last minute:<br/>cancel the previous link, store Registration (email, request id,<br/>hash of a random token, 30 min), keep the request open as long
    A-->>UI: 202 (the same when the email already has an account)
    UI-->>U: "We've sent a link to …"
    A->>M: SMTP in the background: the link, or "you already have an account" with sign-in and reset links
    M-->>U: email
    U->>UI: /complete-registration?token=t
    UI->>A: POST /api/registrations/lookup (X-CSRF: 1) token
    A-->>UI: 200 email (400 registration_link_invalid)
    U->>UI: name + password
    UI->>A: POST /api/registrations/completion (X-CSRF: 1) token, name, password
    Note over A: link pending, email still free: mark it used, create the user<br/>with a verified email; while its sign-in is pending, start Session
    A-->>UI: 200 redirectUrl + Set-Cookie vaultly_sso<br/>(redirectUrl null when the sign-in is over)
    UI->>U: full-page navigation to redirectUrl, or "Go back to the app and sign in"
```

- Passwords are 12–128 characters, hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2, per-password salt,
  upgraded on sign-in when the format changes). They are never logged.
- A failed sign-in always answers `invalid_credentials`, whether the email is unknown, the account has no password or
  the source is paused, after the same hashing work, so responses do not reveal which accounts exist.
- **Nobody else can lock you out.** Wrong passwords are counted per account *and source*: a browser that has signed in
  with the password before is a known device (`vaultly_device` cookie, only its hash stored); any other browser is told
  apart by its client address. Five wrong passwords in a row pause only that source for 15 minutes; the right password
  clears its count. Someone guessing from their own address or browser can never pause the owner's known browser.
  A new device token is issued for every newly known browser, never adopted from the request, so a planted cookie cannot
  make someone else's guesses count against the owner's device. A password reset clears every paused source.
- Sign-in and every registration and reset endpoint are also rate-limited per client address (20 per minute). The client address comes from
  `X-Forwarded-For` of the trusted proxies (`ForwardedHeaders:KnownNetworks`; loopback always), so behind the login
  UI's nginx or Vite proxy it is the browser's, not the proxy's.
- Registration needs a solved **CAPTCHA** (Cloudflare Turnstile). The login UI renders the widget with the site key
  from `GET /api/authorization-requests/{id}` (`captchaSiteKey`) and sends its token as `captchaToken`; the Identity
  service checks it with Cloudflare (`siteverify`, with the client address) before anything else and answers
  `400 captcha_failed` when it is missing, used or not solved, or when Cloudflare cannot be reached (fail closed).
  Tokens work once, so the UI resets the widget after every failed attempt.
- **No account enumeration through registration:** starting one answers 202 for every well-formed email. An email
  that already has an account gets a mail saying so (with links to sign in and to reset the password) instead of a
  registration link; its `Registration` is stored all the same (its link never works), so both cases share the limit
  of one mail per minute per email.
- **The link** works like a reset link: a 256-bit random token, only its SHA-256 hash stored (`Registrations` table),
  once, for `Identity:RegistrationTtlMinutes` (30), only the newest link of an email valid. It is bound to the sign-in
  it started from, which stays open as long, so finishing the registration signs the new account in to that app. When
  that sign-in is over (completed elsewhere), the account is still created and the page says to sign in from the app.
  A link whose email got an account meanwhile (e.g. through Google) answers `registration_link_invalid`.
- Accounts registered with a password before registration links existed may be **unverified**. If someone signs in
  with a provider that verified the same email, the Identity service removes the password from such an account and
  ends its sessions before linking the provider, because whoever registered it may not own the email.

## 7. Password reset

The login page links "Forgot your password?" to `/forgot-password`. The Identity service emails a single-use link; the
user chooses a new password on the login UI and then signs in again (no automatic sign-in).

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant UI as Auth UI
    participant A as Auth service
    participant M as Mail server

    U->>UI: /forgot-password?request=id, enters email
    UI->>A: POST /api/password-reset/requests (X-CSRF: 1) email, request
    Note over A: account exists and no link in the last minute:<br/>cancel the previous link, store PasswordReset<br/>(hash of a random token, 30 min), queue the email
    A-->>UI: 202 (the same when no account exists)
    UI-->>U: "If an account with that email exists, we've sent it a link"
    A->>M: SMTP in the background: reset link + cancel link
    M-->>U: email
    U->>UI: /reset-password?token=t&request=id
    UI->>A: POST /api/password-reset (X-CSRF: 1) token, password
    Note over A: link pending: mark it used, set the password,<br/>verify the email, clear paused sign-in sources, end every session
    A-->>UI: 204
    UI-->>U: "Your password was changed" + Sign in (/login?request=id)
    opt the user did not ask for it
        U->>UI: /cancel-password-reset?token=t, presses "Cancel the link"
        UI->>A: POST /api/password-reset/cancellation (X-CSRF: 1) token
        A-->>UI: 204 (also for unknown or used links)
    end
```

- **No account enumeration through the reset form:** every well-formed email gets 202 and the same message; unknown
  emails send nothing. The mail is sent by a background service, so the response time does not depend on SMTP.
  Registration answers the same way for existing and new emails, so neither form tells which accounts exist.
- **The link:** a 256-bit random token; only its SHA-256 hash is stored, in its own `PasswordResets` table. It works
  once, for 30 minutes, and only the newest link of a user is valid. At most one mail per minute per account, plus the
  per-address rate limit of the password endpoints.
- **Accounts without a password** (registered through Google) get a link too; following it gives them a first password,
  so they can sign in either way. Following the link proves the user owns the email, so it becomes verified (the
  provider-takeover rule in section 6 then no longer removes this password).
- **After a reset** every session of the account ends, so whoever knew the old password is signed out.
- **The token stays out of logs and referrers:** it reaches the API only in a POST body, the pages send no referrer,
  and email bodies are never logged. It stays in the page URL, so a refresh keeps working; the copy in the browser
  history is useless once the link is used, replaced or 30 minutes old.
- The cancel page cancels only when its button is pressed, because mail scanners open the links in emails.
- The Identity service sends its own security emails (`IEmailQueue` → SMTP, `Smtp:*`). App notifications belong in a
  separate notifications service fed by integration events; reset links never travel over the message bus, where the
  outbox would store the raw token.

## 8. Two-step verification

Users turn on a second sign-in step in the web app's Settings. Today the methods are an **authenticator app** (TOTP) and an **email code**; a user may enable several and picks a default.
Users with methods that can be lost (the authenticator) also get one-time **recovery codes**; they exist only while
such a method is on (turning the last one off discards them) and Settings shows them inside that method. The step applies to
every sign-in that starts a new session, with a password or with Google; a silent SSO sign-in reuses a session that
already passed it.

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant UI as Auth UI
    participant A as Auth service

    U->>UI: password form (or back from Google's callback)
    UI->>A: POST …/password-sign-in
    Note over A: password right, user has 2FA, browser not trusted:<br/>store TwoFactorChallenge (hash of a random token, 10 min),<br/>keep the authorization request open as long, no session yet
    A-->>UI: 200 twoFactorRequired, Set-Cookie vaultly_2fa
    Note over A: Google: the callback does the same and<br/>redirects the browser to the login UI /two-factor?request=id
    UI->>A: POST /api/authorization-requests/id/two-factor
    Note over A: trusted browser (vaultly_device): finish now<br/>else start the default method's step (e.g. email the code)
    A-->>UI: methods, default, active method, prompt, resend time
    U->>UI: code (+ "trust this device for 30 days")
    UI->>A: POST …/two-factor/verify (or …/recovery-code)
    Note over A: provider checks the code: pass the challenge,<br/>start the Session (amr adds mfa), issue the auth code,<br/>remember (and maybe trust) the device
    A-->>UI: 200 redirectUrl, Set-Cookie vaultly_sso + vaultly_device, clear vaultly_2fa
    UI->>U: full-page navigation to the client callback
```

- **Methods are plug-ins.** Each `TwoFactorMethod` value has one `ITwoFactorMethodProvider` that starts a step (e.g.
  emails a code), describes it with a generic prompt (`enter_generated_code`, `code_sent` with a masked address) and
  checks codes. The flow, endpoints, storage and UI never mention a method. To add one: the enum value, a provider
  registered with `AddTwoFactorMethod<T>()`, the login UI's `TwoFactorMethod` union and its texts; a new UI
  component only for a new prompt kind. A test fails when a method has no provider.
- **Storage:** what a method needs (the authenticator's key and last used time step, an emailed code) is provider
  state encrypted with ASP.NET Core Data Protection, whose key ring lives in the Identity database
  (`DataProtectionKeys`). Recovery codes are stored as SHA-256 hashes. The challenge stores only the hash of its
  cookie token.
- **Wrong codes:** five per challenge, then it is locked and the user signs in again from the first step. Codes are
  compared in constant time. Authenticator codes are accepted one 30-second step early or late and never twice
  (replay). An emailed code works as long as the challenge; a new one can be requested once a minute, and a refused
  resend sends nothing. Every endpoint is also under the per-address rate limit of the password endpoints.
- **Trusted browsers** (`KnownDevice.TwoFactorTrustedUntil`, 30 days) skip the step. A password reset forgets every
  trust of the account. Google's callback is cross-site, so `vaultly_device` (SameSite=Strict) never reaches it: the
  callback always issues a challenge and the trust check happens when the login UI opens it.
- **`vaultly_2fa`** is `SameSite=Lax` (it is set on Google's redirect back) and scoped to
  `/api/authorization-requests`; it lives as long as the challenge.
- Sessions that passed the step have `SecondFactorVerified`; their access tokens carry `amr` `mfa` besides the first
  method.

### Settings

The web app's Settings page manages the methods through the BFF (`/api/auth/two-factor/…`), which calls the auth
service's bearer endpoints (`/account/two-factor/…`) with the session's access token and passes their
`Vaultly.Identity.ApiContracts` payloads through. Methods travel as their wire names, so neither the BFF nor the
contracts change when a method is added.

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant SPA as Web SPA (Settings)
    participant BFF as Web API
    participant A as Auth service

    U->>SPA: Turn on (authenticator app)
    SPA->>BFF: POST /api/auth/two-factor/methods/authenticator/setup
    BFF->>A: POST /account/two-factor/methods/authenticator/setup (bearer)
    Note over A: provider starts the setup: new key, encrypted<br/>in a TwoFactorSetup (10 min, 5 wrong codes)
    A-->>SPA: prompt scan_qr_code (otpauth URI + key)
    U->>SPA: code from the app
    SPA->>BFF: POST …/methods/authenticator/confirm { code }
    Note over A: provider checks the code: method on (first one is the default),<br/>10 recovery codes when the method gives them and none are left
    A-->>SPA: recoveryCodes (shown once: Copy, Download, Done)
    U->>SPA: Turn off (email codes)
    SPA->>BFF: POST /api/auth/two-factor/confirmation
    Note over A: TwoFactorConfirmation of this session:<br/>default method's step (e.g. email a code)
    U->>SPA: code (or another method, or a recovery code)
    SPA->>BFF: POST …/methods/email/disable { code, isRecoveryCode }
    Note over A: confirmation passes once: method off,<br/>trusted browsers forgotten, email to the owner
```

- **Turning a method on** needs a code that proves the method works (`TwoFactorSetup`, one per user and method; opening
  it again shows the same setup, "resend" starts over). Turning on needs no other confirmation: it only makes sign-in
  stricter.
- **Changes that weaken or reveal** (turning a method off, new recovery codes) need a code from one of the user's
  methods or a recovery code, entered in a `TwoFactorConfirmation` bound to the caller's session. It works once,
  expires with the step's lifetime and locks after five wrong codes; a locked one blocks new confirmations in that
  session until it would have expired, so a stolen session cannot keep guessing.
- Choosing the default method needs no code. Every change (on, off, new codes) emails the account's owner.
- Refusals are `{ "error": … }` (400): `invalid_code`, `expired`, `too_many_attempts`, `resend_too_soon`,
  `method_not_enabled`, `method_already_enabled`, `invalid_input`.

## Lifecycles

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Pending: GET /authorize (no SSO)
    Pending --> Completed: Google callback issues an auth code
    Pending --> Expired: 10 min without sign-in
    Completed --> [*]
    Expired --> [*]
    note right of Pending
        Only a pending request can start a provider login
        and complete; the login UI shows other states as
        "This sign-in link is no longer valid".
    end note
```

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Issued: callback or SSO in /authorize
    Issued --> Redeemed: POST /token with matching client, redirect_uri and PKCE verifier
    Issued --> Burned: POST /token with a wrong client, redirect_uri or verifier
    Issued --> Expired: 2 min
    Redeemed --> [*]
    Burned --> [*]
    Expired --> [*]
```

## Security controls

| Threat | Control | Where |
|---|---|---|
| Token theft from the browser (XSS) | Tokens never reach the browser; only HttpOnly cookies | BFF + Redis |
| CSRF against cookie-authenticated API | `X-CSRF: 1` required on every `/api/*` call; `SameSite=Strict` session cookie | `CsrfHeaderMiddleware` |
| CSRF against the admin console API | `X-CSRF: 1` required on every `/api/admin/*` call except the sign-in navigation; responses are `no-store` | `AdminEndpoints.RequireCsrfHeader` |
| Admin console used without the role, or after losing it | Role read from the database on every admin call, not from a token | `AdminEndpoints.RequireAdminAsync`, `GetConsoleUser` |
| Locking everyone out of the console | The last admin cannot be demoted | `RoleAssignment` |
| Locking everyone out of signing in | The last configured, enabled sign-in method cannot be switched off | `SignInSettings.Disable` |
| Signing in with a switched-off method | Checked when the provider login starts and again on its callback | `SignInMethodGuard` |
| Password guessing | 5 wrong passwords in a row pause that source (known device or client address) for 15 min; per-address rate limit on the password endpoints | `SignInThrottle`, `SignInWithPasswordHandler`, `PasswordEndpoints` |
| Locking the owner out by guessing wrong on purpose | Failures count per source: a known device (`vaultly_device` cookie) is never paused by failures from elsewhere; device tokens are always issued, never adopted | `KnownDevice`, `DeviceRecognition`, `DeviceCookie` |
| Spoofed client address | `X-Forwarded-For` is honoured only from configured proxy networks (and loopback) | `TrustedProxies`, `UseForwardedHeaders` |
| Bots creating accounts | Cloudflare Turnstile token checked server-side before a registration link is sent, fail closed; per-address rate limit; one mail per minute per email | `ICaptchaVerifier`, `TurnstileCaptchaVerifier`, `StartRegistrationHandler` |
| Stolen password | Optional two-step verification (authenticator, email code, recovery codes) before any session exists; 5 wrong codes lock the challenge | `SignInGate`, `TwoFactorChallenge`, `ITwoFactorMethodProvider` |
| Replayed or guessed second-factor codes | TOTP time step remembered per credential; codes compared in constant time; 10-minute challenge bound to the browser by a cookie hash | `AuthenticatorProvider`, `OneTimeCodes`, `TwoFactorChallengeCookie` |
| Second-factor secrets leaking from the database | Provider state encrypted with Data Protection; recovery codes hashed | `DataProtectionSecretProtector`, `User.RecoveryCodes` |
| Email code flooding | One code per minute per challenge, refused resends send nothing; per-address rate limit | `TwoFactorChallenge.EnsureCanStartStep`, `EmailCodeProvider` |
| Account enumeration through sign-in | One answer (`invalid_credentials`) and the same hashing work for every failure | `SignInWithPasswordHandler`, `IPasswordHasher.VerifyWithoutAccount` |
| Taking over an account through password reset | Single-use 256-bit token, only its hash stored, 30 min, only the newest link valid; the owner can cancel it from the email; reset ends every session | `PasswordReset`, `ResetPasswordHandler` |
| Account enumeration or mail flooding through password reset | Same 202 and message for every email; mail sent in the background; one mail per minute per account; per-address rate limit | `RequestPasswordResetHandler`, `PasswordReset.AllowsAnotherAt`, `PasswordEndpoints` |
| Reset token leaking from the browser | Token sent to the API only in a POST body, no referrer; single-use and short-lived, so the copy left in the address bar and history expires with it; email bodies never logged | `index.html`, `nginx.conf.template`, `EmailMessage.ToString` |
| Login CSRF on the password endpoints | `X-CSRF: 1` required; no CORS | `CsrfHeaderFilter` |
| Pre-registering someone else's email | Password accounts are created only from a link emailed to the address; older unverified password accounts lose their password and sessions when a provider proves who owns the email | `Registration`, `CompleteRegistrationHandler`, `User.SecureWithVerifiedEmail`, `HandleOAuthCallbackHandler` |
| Login CSRF / forged callback | `state` bound to the encrypted `vaultly-login` cookie, compared in constant time | `AuthEndpoints.CallbackAsync` |
| Intercepted authorization code | PKCE S256, code bound to client + redirect URI, client secret at `/token`, single use, burned on failure | `Session.ConsumeAuthCode`, `CodeChallenge` |
| Open redirect | Clients and redirect/post-logout URIs registered per client; invalid ones are never redirected; `returnUrl` must be a local path in the SPA and in the BFF | `ClientRegistry`, `StartAuthorizationHandler`, `SanitizeReturnUrl`, `readLocalPath` |
| Session fixation | New random session id on every sign-in, previous session deleted | `UserSessionService.SignInAsync` |
| Refresh token replay | Rotation on every use; reuse revokes the whole session | `RefreshSessionHandler` |
| Redis dump | Keys are hashed session ids, payloads encrypted | `DistributedWebSessionStore` |
| DB leak | Only hashes of codes, refresh tokens and SSO tokens are stored | Identity domain |
| Token leakage to the services | BFF strips cookies and the CSRF header before forwarding; the gateway replaces the access token with an internal token for the one service it calls | `GatewayRequestTransformer`, `InternalTokens.AddInternalTokenTransform` |
| A service reached with a token meant for another one | Internal tokens carry the called service as audience; services validate issuer, audience, signature and expiry | `InternalTokenIssuer`, `Vaultly.Core.Authentication` |

## What the user sees when something fails

| Situation | Page |
|---|---|
| Sign-in link expired or already used | Auth UI `/login`: "This sign-in link is no longer valid." |
| Google denied or failed, callback error | Auth UI `/error?code=access_denied`, `login_failed` or `request_expired` |
| Unknown client or unregistered `redirect_uri` at `/authorize` | Auth UI `/error?code=invalid_request` |
| `state` mismatch or failed code exchange in the BFF | Web `/login?error=invalid_state` or `login_failed` with "Try again" |
| Two-step verification expired or locked after 5 wrong codes | Auth UI `/two-factor`: "This sign-in expired or had too many wrong codes. Sign in again." + back to sign in |
| Password reset link used, expired, replaced or cancelled | Auth UI `/reset-password`: "This link is no longer valid. Ask for a new one from the sign-in page." |
| Session ended (refresh rejected) | Web landing page; "Log in" is silent if the SSO session is still active |
| `/app` opened without a session | Web landing page; "Log in" returns to the page the user asked for |

## Configuration

| Setting | Service | Default | Notes |
|---|---|---|---|
| `Identity:Clients[]` | auth | `vaultly-web` | Client id, secret, display name, redirect URIs, post-logout URIs (exact or `…/*`) |
| `Identity:LoginUiBaseUrl` | auth | empty (same origin as `Identity:PublicBaseUrl`) | Browser-facing URL of the separately hosted login UI. Dev and Docker: `http://localhost:5174` |
| `Identity:AccessTokenTtlMinutes` | auth | 15 | |
| `Identity:RefreshTokenTtlDays` | auth | 30 | |
| `Identity:AuthCodeTtlMinutes` | auth | 2 | |
| `Identity:AuthorizationRequestTtlMinutes` | auth | 10 | |
| `Identity:SsoSessionTtlHours` | auth | 12 | |
| `Identity:PasswordResetTtlMinutes` | auth | 30 | How long an emailed reset link works |
| `Identity:RegistrationTtlMinutes` | auth | 30 | How long an emailed registration link works; its sign-in stays open as long |
| `Identity:TwoFactorChallengeTtlMinutes` | auth | 10 | How long a two-factor step works (and its emailed code): of a sign-in, of turning a method on, of confirming a change in Settings |
| `Identity:TwoFactorTrustDays` | auth | 30 | How long a trusted browser skips two-step verification |
| `ForwardedHeaders:KnownNetworks` | auth | empty (loopback only) | Proxy networks (CIDR) whose `X-Forwarded-For` gives the client address for throttles and rate limits. Docker: `172.16.0.0/12` (the Compose network of the login UI's nginx) |
| `Smtp:Host`, `Smtp:Port`, `Smtp:UseStartTls`, `Smtp:Username`, `Smtp:Password`, `Smtp:FromAddress`, `Smtp:FromName` | auth | empty host (= no emails, logged); Development: `localhost:1025` without TLS | Mail server for reset emails; password only via environment. Docker: Mailpit (`http://localhost:8025`) |
| `Captcha:SiteKey`, `Captcha:SecretKey` | auth | required (startup fails without them); Development: Cloudflare's always-pass test keys | Cloudflare Turnstile keys for registration; secret only via environment (`Captcha__SecretKey`) |
| `Identity:BootstrapAdmin:Email` | auth | empty | First admin, applied at startup only while no admin exists. Docker: `BOOTSTRAP_ADMIN_EMAIL` in `auth/.env` |
| `Identity:BootstrapAdmin:Password` | auth | empty | Optional password for that admin when it has none (environment only). Docker: `BOOTSTRAP_ADMIN_PASSWORD` |
| `Auth:IdentityBaseUrl`, `Auth:ClientId`, `Auth:ClientSecret` | web API | – | Secret only via environment (`Auth__ClientSecret`) |
| `Auth:IdentityInternalBaseUrl` | web API | unset (= `Auth:IdentityBaseUrl`) | Server-to-server address of the auth service (`/token`, `/revoke`, `/sessions`) when it differs from the browser-facing one, e.g. `http://identity-api:8080` in Docker |
| `Auth:PublicOrigin` | web API | – | Callback and post-logout URLs are built from it |
| `Auth:LoginTimeoutMinutes`, `Auth:AccessTokenRefreshSkewSeconds` | web API | 10, 60 | |
| `ConnectionStrings:Redis` | web API | `localhost:6379` | Required outside Development |
| `Web:GatewayBaseUrl` | web API | Development: `http://localhost:5000` | `/api/x` is forwarded to `{GatewayBaseUrl}/x`; Docker: `http://gateway:8080` |
| `UserTokens:Issuer`, `UserTokens:Audience`, `UserTokens:JwksUrl` | gateway | Development: `http://localhost:5096`, `vaultly.api`, its JWKS | JWKS fetched directly (not via discovery, which names the browser-facing URL); Docker: `http://identity-api:8080/.well-known/jwks.json` |
| `InternalTokens:Issuer`, `InternalTokens:LifetimeMinutes` | gateway | `vaultly-gateway`, 5 | |
| `InternalTokens:SigningKeyPem` / `SigningKeyPemFilePath` | gateway | `.secrets/gateway-signing-key.pem` (auto-generated in Development) | Secret; never logged |
| `InternalTokens:Issuer`, `InternalTokens:Audience`, `InternalTokens:JwksUrl` | domain service | – | The gateway's issuer, the service's cluster id, the gateway's `/.well-known/jwks.json` |
| `Database:MigrateOnStartup` | auth, domain service | `false` (Development: `true`) | Applies EF Core migrations to the service's DB on startup; single-instance setups only |

Local development ports: web SPA 5173 (proxies `/api` to 5180), web API 5180, gateway 5000, accounts 5101, auth service 5096, auth UI 5174
(proxies auth API paths to 5096). The Docker Compose stack (root `README.md`) uses the same ports and topology:
nginx containers take the place of the two Vite dev servers.

Neither API serves a frontend. Each SPA is hosted by its own web server, which proxies the API paths so the SPA and
its API share one origin for cookies.

## Code map

| Step | Code |
|---|---|
| SPA route guards, landing page, login and logout navigation | `web/src/web/src/app/routes/*`, `web/src/web/src/pages/landing`, `web/src/web/src/features/login`, `web/src/web/src/domain/identity` |
| BFF login, callback, logout, user, sessions | `web/src/api/Vaultly.Web.Api/Features/Auth/AuthEndpoints.cs` |
| BFF session, refresh, lock, Redis store | `web/src/api/Vaultly.Web.Api/Features/Auth/Sessions/` |
| BFF client of the auth service | `web/src/api/Vaultly.Web.Api/Features/Auth/IdentityService/IdentityServiceClient.cs` |
| API forwarding to the gateway | `web/src/api/Vaultly.Web.Api/Features/Web/ApiProxy/` |
| Gateway: access token validation, policies | `gateway/src/Vaultly.Gateway/UserTokens/` |
| Gateway: internal tokens, their JWKS | `gateway/src/Vaultly.Gateway/InternalTokens/` |
| Gateway routes to the services | `gateway/src/Vaultly.Gateway/appsettings.json` (`ReverseProxy`) |
| Service side: internal token validation | `core/src/Vaultly.Core.Authentication/` (tests: `TestGateway` in `core/src/Vaultly.Core.Testing/`) |
| Two-step verification: gate, challenge, method providers | `auth/src/Vaultly.Identity.Application/SignIn/SignInGate.cs`, `…/Application/TwoFactor/`, `…/Application/Features/TwoFactorSignIn/`, `…/Infrastructure/TwoFactor/AuthenticatorProvider.cs`, login UI `auth/web/src/pages/two-factor`, `auth/web/src/features/verify-two-factor` |
| Two-step verification settings | `auth/src/Vaultly.Identity.Application/Features/TwoFactorSettings/`, `…/Api/Endpoints/TwoFactorSettingsEndpoints.cs`, BFF `web/src/api/Vaultly.Web.Api/Features/Auth/TwoFactorSettingsEndpoints.cs`, SPA `web/src/web/src/features/manage-two-factor` |
| Token claim names, roles | `auth/src/Vaultly.Identity.PublicTypes/` (referenced by the gateway and core) |
| `/token`, `/revoke`, `/sessions`, `/account/two-factor` request/response models | `auth/src/Vaultly.Identity.ApiContracts/` (referenced by the BFF) |
| Auth HTTP endpoints | `auth/src/Vaultly.Identity.Api/Api/OAuthEndpoints.cs`, `AdminEndpoints.cs` (admin console) |
| Auth use cases (CQRS) | `auth/src/Vaultly.Identity.Application/Features/<Area>/<UseCase>/` |
| Auth domain rules | `AuthorizationRequest`, `Session`, `AuthCode`, `CodeChallenge` in `auth/src/Vaultly.Identity.Domain` |
| Login UI | `auth/web/src/pages/{login,register,complete-registration,sign-in-error,logged-out}`, `auth/web/src/features/{sign-in-with-provider,sign-in-with-password,start-registration,complete-registration}`, `auth/web/src/domain/registration` |
| Password reset | `auth/src/Vaultly.Identity.Domain/PasswordResets/`, `Features/Passwords/{RequestPasswordReset,ResetPassword,CancelPasswordReset}`, `Infrastructure/Email/`; UI `auth/web/src/pages/{forgot-password,reset-password,cancel-password-reset}` |
| Password sign-in and registration | `auth/src/Vaultly.Identity.Api/Endpoints/{PasswordEndpoints,RegistrationEndpoints}.cs`, `Features/Passwords/SignInWithPassword`, `Features/Registrations/{StartRegistration,GetRegistration,CompleteRegistration}`, `Domain/Registrations` |
| Admin console | `auth/web/src/pages/{admin-console,admin-users,admin-sign-in-methods}`, `auth/web/src/features/{assign-user-role,toggle-sign-in-method}` |
