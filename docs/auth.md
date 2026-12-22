# Sign-in and access (Rauthy OIDC)

Sign-in uses the Rauthy OIDC provider with authorization code + PKCE (S256). The app keeps a cookie session that expires after 8 hours without activity (sliding), and never runs longer than 24 hours after sign-in. Access is decided only by verified `(issuer | subject)` identities or by the configured roles claim from a token issued by the configured authority. Email and display name never grant access.

Authoring is a shared-author model: any user with the Author role can edit any project and any processing job, not only the ones they created.

## Configuration

Config section `Auth` (environment: `Auth__Authority`, `Auth__ClientId`, and so on). Sign-in is disabled when `Authority` or `ClientId` is empty: protected pages return 503 "Sign-in is not configured", public pages keep working.

| Key | Purpose |
| --- | --- |
| `Auth:Authority` | Rauthy issuer URL. Must equal the `issuer` field of its discovery document exactly. |
| `Auth:ClientId` | Rauthy client ID. |
| `Auth:ClientSecret` | Only if the client is confidential. Store as a secret, never in the repo or image. |
| `Auth:Scopes` | Default `openid`, `profile`, `email`. `openid` is always added. |
| `Auth:RoleClaim` | Claim holding roles, default `roles`. |
| `Auth:SuperAdminRole`, `Auth:AuthorRole` | Role names that grant access. Empty disables role grants. A role grants access only when the token's issuer equals `Auth:Authority`. |
| `Auth:SuperAdminSubjects`, `Auth:AuthorSubjects` | Lists of `issuer|subject` values. |
| `Auth:SingleSignOut` | `true` also ends the Rauthy session on logout. Default `false`. |
| `Auth:RequireHttpsMetadata` | Default `true`. |
| `PublicOrigin` | Public origin, for example `https://projects.darelisme.my.id`. Required in `Production`: startup fails if it is empty. Outside Production it defaults to `http://localhost:8080`. The sign-in callback must come from this origin, or sign-in returns 500 "Sign-in origin does not match PublicOrigin." |
| `DataProtection:KeysPath` | Key directory, default `.data/keys` relative to the content root. Mount it as a persistent volume. Keys are stored unencrypted. Anyone who can read this directory can forge session cookies, so restrict access to it and to the volume that holds it. |

When `PublicOrigin` is HTTPS, requests for its host are treated as HTTPS, so sign-in works even if the reverse proxy does not forward the scheme. Serve that host only over HTTPS. Configure the proxy's known addresses (`Proxy:KnownProxies` or `Proxy:KnownNetworks`) so the app sees real visitor addresses.

## Rauthy client settings

- Client type: confidential (with `Auth:ClientSecret`) or public with PKCE only.
- Redirect URI: `{PublicOrigin}/signin-oidc`
- Post-logout redirect URI: `{PublicOrigin}/signout-callback-oidc`
- Response type: `code`. PKCE challenge method: `S256`.
- Scopes: `openid` plus any profile scope the app needs.
- Roles: the `roles` claim (or the value of `Auth:RoleClaim`) must appear in the ID token or the userinfo response. Verify with a test login.

## Finding the `issuer|subject` value

1. Issuer: `curl -s https://<rauthy-host>/auth/v1/.well-known/openid-configuration` and read `issuer`. Copy it exactly.
2. Subject: the user's Rauthy ID, which is the `sub` claim. Copy it from the Rauthy admin UI for that user.
3. Combine them as `<issuer>|<subject>`, for example `https://auth.example.com/auth/v1|8f2c...`.

Never paste tokens into tickets or logs.

## Recovery

- Locked out of superadmin: set `Auth__SuperAdminSubjects__0=<issuer>|<subject>` in the deployment environment and restart the container. Sessions survive restarts because the data protection keys persist.
- Rauthy down: existing sessions keep working until they expire. New sign-ins return 503. There is no local bypass by design.
- Revoke a user: remove the subject or role in Rauthy and in the config, then restart. Role and subject changes apply at the next sign-in. Access is checked against the cookie session, so a removed user keeps access until their session expires: 8 hours after last activity, and no later than 24 hours after sign-in.
- Upgrading: sessions created before the 24-hour limit have no sign-in time. They are signed out on their next request, and users sign in again once.
- Force-logout everyone: stop the app, delete the contents of `.data/keys`, and start it again. All sessions become invalid. Back up this directory with the database.
- Losing `.data/keys` logs everyone out. It does not affect data.
