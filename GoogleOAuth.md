# Sign in with Google — Setup Guide

The backend integrates Google OAuth2 via ASP.NET Core's built-in handler
(`Microsoft.AspNetCore.Authentication.Google`). The Client ID and Client Secret
are read from configuration (`GoogleAuth:ClientId` / `GoogleAuth:ClientSecret`) and
are **never hardcoded**. In the local docker-compose flow they are supplied through
the `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET` variables in `.env` (see
`.env.example`).

## 1. Google Cloud Console setup

1. Open the [Google Cloud Console](https://console.cloud.google.com/) and select
   (or create) a project.
2. Navigate to **APIs & Services → Credentials** and click **Create credentials →
   OAuth client ID**.
3. **Application type:** choose **Web application**.
4. **Authorized JavaScript origins** (development):
   - `http://localhost:4200` (dev SPA)
   - `http://localhost` (docker SPA)
   - Add your production origin, e.g. `https://yourdomain.com`
5. **Authorized redirect URIs** (required — the backend appends nothing):
   ```
   http://localhost:5255/api/auth/signin-google
   http://localhost/api/auth/signin-google
   https://yourdomain.com/api/auth/signin-google
   ```
   These must match the backend callback URL. The separate frontend landing page uses `Frontend:BaseUrl` (default
   `http://localhost:4200`, overridable via `Frontend__BaseUrl` or
   `Cors__AllowedOrigins`).
6. Click **Create**. Google shows the **Client ID** and **Client Secret**.

> **CORS note:** The SPA and API run on different origins. Google returns the
> browser to the frontend at `/auth/callback#access_token=...`. The fragment is
> not sent to the backend. No extra CORS config is needed for the Google redirect
> itself because the browser lands directly on the SPA origin.

## 2. Configuring the API

Choose ONE of the following (highest precedence wins):

### a) User secrets (local development, recommended)
```
dotnet user-secrets set GoogleAuth:ClientId "<YOUR_CLIENT_ID>"
dotnet user-secrets set GoogleAuth:ClientSecret "<YOUR_CLIENT_SECRET>"
```
Run from the `MechanicShop.Api` directory (a `UserSecretsId` is declared in
`MechanicShop.Api.csproj`).

### b) Environment variables (deployment)
```
GoogleAuth__ClientId=<YOUR_CLIENT_ID>
GoogleAuth__ClientSecret=<YOUR_CLIENT_SECRET>
```
Docker Compose already forwards `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET` from
`.env` as `GoogleAuth__ClientId` / `GoogleAuth__ClientSecret`.

### c) `appsettings.json` (not recommended for secrets — prefer (a)/(b))
Add the values under `"GoogleAuth"`.

### d) Frontend `Frontend:BaseUrl`
Ensure the redirect URI used by the browser matches. Default is
`http://localhost:4200`; override with `GoogleAuth__Frontend__BaseUrl` is NOT
used — the frontend base comes from `Frontend__BaseUrl` (or appsettings
`Frontend:BaseUrl`). To change the frontend origin, set
`FRONTEND_BASE_URL` in `.env` and use that URL in your Google "Authorized
redirect URIs" and as the SPA's actual URL.

## 3. How the flow works

1. User clicks **Sign in with Google** on the login/portal screen.
2. SPA calls `GET /api/auth/google` → the API responds with a 302 to Google.
3. User consents on Google. Google redirects back to
   `GET /api/auth/signin-google?code=...`. The ASP.NET Core Google handler
   validates the code and signs in via a short-lived, HttpOnly cookie
   (`MechanicShop.External`, lifetime 10 minutes) — this cookie is only for the
   external login and is not the session for regular users.
4. The API redirects the browser back to
   `<FrontendBaseUrl>/auth/callback#access_token=<jwt>&expires_in=<sec>&returnUrl=<path>`.
5. The SPA's `/auth/callback` page reads the fragment, stores the JWT, fetches
   `GET /api/auth/me` to learn the user profile, and navigates to the target page.

### Account linking
- If an account with the same email already exists (password or any provider),
  Google is linked to it and the existing account is returned — no duplicates.
- If none exists, a new Customer account + customer profile are provisioned
  (Google-only: no password).
- If the email was already used by an account that has a **different Google
  provider key**, the link fails and you're asked to try the other provider.

### Failure paths
- `GET /api/auth/google` returns a validation error ("Sign-in with Google is not
  configured…") when `ClientId`/`ClientSecret` are missing.
- `GET /api/auth/google-failure?error=...` surfaces Google-side failures
  (denial, invalid code, etc.).
- `GET /api/auth/google-callback-complete` returns `Auth.GoogleFailed` /
  `Auth.GoogleIncomplete` when the external-login cookie is missing/invalid.

### Scopes
The handler requests the default OAuth2 scope set (`openid profile email`) — enough
to get `email`, `name`, and the `sub` (Google subject) needed for account lookup.

## 4. Testing locally

- `docker compose up --build` (with `.env` containing the Google credentials).
- Open the SPA, click **Sign in with Google**, complete Google consent, and verify
  you land back on the portal with a signed-in session.
- The SPA's login page also shows a "Google" button that calls
  `GET /api/auth/google`.

## Access from another device on the same Wi-Fi

Open the host computer's LAN address (currently http://192.168.1.19), not localhost. Docker's production SPA uses same-origin /api requests through nginx; angular.json must select environment.prod.ts for production builds.

Email/password login can use the LAN origin. Google OAuth cannot use a raw LAN IP or plain HTTP outside localhost. To enable Google login on other devices, configure an HTTPS domain, register https://YOUR_DOMAIN/api/auth/signin-google in Google Cloud, set FRONTEND_BASE_URL to that HTTPS origin, and configure TLS/proxy forwarding for the same domain. Do not substitute a LAN IP in Google's redirect configuration. See https://developers.google.com/identity/protocols/oauth2/web-server#uri-validation .

## OAuth incident verified 2026-11-23

The running OAuth endpoints belong to Mechanic-Shop-Project under C:\Cash_EXPRESS. Logs of the reported failures show direct GET requests to /api/auth/signin-google with no query parameters. These have neither state nor code and MUST fail validation. Start at /login and click Continue with Google (or GET /api/auth/google); never bookmark the callback as a login link.

Verified route chain:
1. /api/auth/google -> Google authorization with protected state, PKCE and prompt=select_account.
2. Google -> /api/auth/signin-google?state=...&code=... (ASP.NET Core Google middleware).
3. /api/auth/google-callback-complete -> /auth/callback -> authenticated /portal.

Current Google Cloud web-client redirect URI (accepted during live browser sign-in):
https://myers-activity-celebrate-appliances.trycloudflare.com/api/auth/signin-google

Do not register /api/auth/google, /api/auth/google-callback-complete or /auth/callback as the Google callback. Authorized JavaScript origins are not used by this server-side OAuth handler; if configuring that field, use only https://myers-activity-celebrate-appliances.trycloudflare.com, without a path. Keep existing localhost redirect entries if still needed.

Effective runtime: ASPNETCORE_ENVIRONMENT=Production; GoogleAuth__ClientId and GoogleAuth__ClientSecret are configured (values not recorded). compose.tunnel.yml sets Hosting__PublicOrigin and Frontend__BaseUrl to the HTTPS origin above, overriding the local defaults. Use all three compose files while the tunnel is active.

Cookies: correlation cookie is HttpOnly, Secure=Always, SameSite=None, host-only (no Domain), Path=/api/auth/signin-google. External cookie is HttpOnly, Secure=Always in Production, SameSite=Lax, host-only, Path=/api, 10-minute lifetime, no sliding expiration. Provider access tokens are not retained in the external cookie.

HTTPS: Cloudflare terminates TLS; nginx reaches Kestrel over HTTP and writes X-Forwarded-Proto=$scheme (HTTP on this hop). Program.cs recognizes ONLY the explicitly configured Hosting:PublicOrigin host and sets the request scheme to HTTPS before authentication. Arbitrary forwarded headers are not trusted, and no KnownProxies/KnownNetworks allow-all setting was added. The public challenge was verified to emit the exact HTTPS redirect_uri above.

Persistence fix: existing /root/.aspnet/DataProtection-Keys files were migrated privately into Docker volume mechanic-shop-project_api-data-protection. docker-compose.yml mounts the same directory across API recreation. No keys were committed or displayed; files use restricted permissions. Keep this volume when redeploying. nginx now re-resolves the API using Docker DNS to avoid stale-container-IP 502 responses.

Verification: production API/frontend images built; full real Google account-selection/callback/profile-bootstrap flow reached the authenticated portal. Missing state, tampered state and absent correlation cookie were rejected. A separate round trip generated state, recreated the API container, then submitted a provider-denial callback using that original state: the provider denial was recognized instead of invalid-state failure, demonstrating persistent key continuity. Failure responses remain HTTP 401. OAuth state, correlation validation and PKCE remain enabled.
