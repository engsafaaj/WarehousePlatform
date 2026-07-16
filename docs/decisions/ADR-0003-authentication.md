# ADR-0003 — Authentication: Consume External OIDC as a JWT Resource Server

- Status: **Accepted** (self-issuing sub-decision **Proposed/Pending**)
- Date: 2026-07-16
- Deciders: Principal Architect
- Related: ADR-0005, RISKS R-08, R-14, ASSUMPTIONS A-04, DEPENDENCIES (rejected: Duende)

## Context

The API needs authentication and authorization for multiple client types: WPF (Windows desktop), MAUI (mobile, no Linux), Blazor Web App (BFF, server-side tokens), and server-to-server integrations. Building an OAuth2/OIDC provider from scratch is a well-known way to introduce security holes and waste months.

Commercial options (Duende IdentityServer) carry production licensing cost — unacceptable for this project (RISKS R-14). We want to consume a standard external Identity Provider and only self-issue tokens if a deployment genuinely lacks one.

Stack pins: external OIDC + ASP.NET Core JWT resource server; Keycloak 26 for dev; OpenIddict (OSS) if self-issuing becomes required; **no Duende**.

## Decision

- **The API is a JWT resource server.** It validates bearer JWTs (issuer, audience, signature via JWKS, expiry, required scopes/roles) using `Microsoft.AspNetCore.Authentication.JwtBearer`. It does **not** implement token issuance itself in the default configuration.
- **Identity is provided by an external OIDC provider.** Keycloak 26 in development; a customer IdP (or hosted Keycloak) in production.
- **Flows:**
  - **Authorization Code + PKCE** for interactive user apps (WPF, MAUI, Blazor). Blazor uses the **BFF pattern** — tokens held server-side, browser gets a cookie, no access token in the SPA.
  - **Client Credentials** for server-to-server / integration callers.
- **Authorization** is enforced in the Application/Web layer via permission/role policies, evaluated per endpoint. Every protected endpoint has an authorization test (TEST_STRATEGY AUTHZ; RISKS R-08). Tenant scoping (`OrganizationId`, warehouse scope) is enforced independently of authentication (isolation tests S13, S14).
- **We explicitly reject Duende IdentityServer** due to commercial licensing cost.
- **Self-issuing sub-decision (Proposed/Pending):** if a deployment has no external IdP, adopt **OpenIddict (OSS, Apache-2.0)** to self-issue tokens, keeping the API's resource-server model unchanged (issuer becomes our own, JWKS published, signing keys in the secret store with rotation). This remains Proposed until a concrete deployment requires it (ASSUMPTIONS A-04).

## Consequences

**Positive**
- No home-grown crypto/OAuth; standard, audited flows.
- Zero auth-provider license cost; Keycloak and OpenIddict are OSS.
- Resource-server model is identical whether tokens come from Keycloak or (later) OpenIddict — swapping issuers is configuration, not rewrite.
- BFF for Blazor keeps access tokens out of the browser.

**Negative / cost**
- A dependency on an external IdP being available/configured per environment (ASSUMPTIONS A-04); mitigated by the OpenIddict fallback path.
- Auth misconfiguration (wrong audience/issuer) is a real risk (RISKS R-08); mitigated by validation config + negative authz tests + per-env realm review.
- Keycloak is another moving part to run in dev/staging/prod (operational).

**Neutral**
- Permission model lives in-app (not fully delegated to the IdP), so authorization logic is testable and provider-independent.

## Alternatives considered

| Alternative | Why not |
|-------------|---------|
| Duende IdentityServer | Commercial license cost (RISKS R-14). |
| Build OAuth/OIDC from scratch | High risk of security defects; reinventing a solved problem. |
| ASP.NET Core Identity with cookies only | Insufficient for multi-client + S2S + standard OIDC federation; no standard token model for mobile/desktop. |
| Auth0 / Azure AD B2C only | Viable as an external IdP (the model supports it) but not mandated; we stay provider-neutral and self-hostable (Keycloak). |
| OpenIddict as default issuer now | Unnecessary if an external IdP exists; kept as fallback to avoid running our own issuer prematurely. |

Reconsider (activate the self-issuing sub-decision) if: a deployment lacks an external OIDC provider → adopt OpenIddict via a follow-up ADR flipping this sub-decision to Accepted.
