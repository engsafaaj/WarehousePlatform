# ADR-0016 — Self-issued symmetric-key JWT and the pilot login endpoint

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0003 (authentication — external OIDC), ADR-0015 (deployment), AGENTS.md §8

## Context
ADR-0003 makes the API a JWT **resource server** that trusts an external OIDC provider. The PHASE-12
pilot host (MonsterASP.NET) has **no OIDC provider available**, so with only the OIDC path the API could
validate nothing and every protected endpoint returned 401 — the deployed app was not actually usable.
To make the pilot **functional end to end** (and testable from the thin clients) without standing up an
IdP, a self-contained authentication mode is needed. This was the "self-issuing OIDC" decision left pending.

## Decisions

1. **Optional symmetric-key (HS256) validation mode.** When `Jwt:SigningKey` is configured,
   `AddWarehouseSecurity` validates HS256 tokens signed with that shared secret (issuer/audience checked
   when `Jwt:Issuer`/`Jwt:Audience` are set). When `Jwt:SigningKey` is absent, the API keeps the ADR-0003
   external-OIDC (asymmetric/JWKS via `Jwt:Authority`) behaviour unchanged. The two modes are mutually
   exclusive per deployment; the signing key takes precedence when present. All existing validations still
   apply (signed tokens required — alg=none rejected; lifetime, audience, signature).

2. **A self-issued pilot login endpoint.** When (and only when) `Jwt:SigningKey` is set, the API exposes
   `POST /api/v1/auth/token` — username/password in, a signed HS256 bearer token out (8 h). It validates a
   single configured pilot credential (`Auth:Pilot:Username`/`Password`, constant-time compare) and issues
   a token carrying the pilot org (`Auth:Pilot:OrganizationId`), `platform_admin`, and the full permission
   set. It is anonymous + rate-limited (the sensitive fixed-window policy). In OIDC deployments the endpoint
   is absent and tokens come from the IdP instead.

3. **The clients log in with username/password against this endpoint.** The thin prototypes (WPF/MAUI/Blazor)
   use a shared `PilotAuth.LoginAsync` (in the SDK) to exchange credentials for a token, then store it per
   platform (Blazor → server-side auth cookie/BFF; WPF → DPAPI; MAUI → SecureStorage). This replaces the
   OIDC Auth-Code+PKCE flow for the pilot; the token-storage and no-business-logic rules (ADR-0014) are
   unchanged.

## Security posture
- The signing key and pilot password are **secrets** supplied only via the host config
  (`appsettings.Production.json` on the host, generated from gitignored files — never committed;
  `deploy/pilot-secrets.env`, `constring.txt`, `*.publishSettings` are all gitignored).
- Anyone holding the signing key can mint tokens — so it is a strong random secret, host-only. The pilot
  login is a single shared admin credential appropriate for a **pilot**, rate-limited against brute force.
- **This is a pilot mode, not the GA authentication story.** GA should return to external OIDC per ADR-0003
  (Keycloak/OpenIddict): register real clients, per-user identities/roles, and remove the pilot login. The
  symmetric mode + pilot login are gated entirely on `Jwt:SigningKey` being configured, so switching to OIDC
  is a config change (drop the key, set the authority) that makes `/auth/token` disappear.

## Consequences
- The deployed pilot is fully usable: clients log in and perform real operations against the live API.
- No external IdP dependency for the pilot; one config switch flips between pilot and OIDC modes.
- A shared credential and a symmetric key are acceptable for a pilot but must not ship to GA — tracked for
  the OIDC restoration (BACKLOG / ADR-0003 follow-up).

## Alternatives considered
- **Stand up Keycloak for the pilot**: correct for GA but heavy for a free-hosting pilot with no container
  runtime; deferred.
- **Pre-minted long-lived token baked into clients**: worse (no login UX, no rotation, token in client
  binaries); rejected.
- **No auth / anonymous pilot**: violates AGENTS.md §8 and the whole permission model; rejected.
