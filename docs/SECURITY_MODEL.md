# WarehousePlatform — Security Model

> Status: Baseline · Last updated: 2026-07-16 · Owner: Application Security
> Frameworks: **OWASP API Security Top 10 (2023)** + **OWASP Top 10 (2021)**. AuthN via external OIDC; **we do not build OAuth from scratch.**

---

## 1. Authentication

| Aspect | Decision |
|---|---|
| Protocol | OIDC / OAuth 2.1 against an **external IdP** (Keycloak 26 in dev; customer IdP in prod) |
| API role | **JWT bearer resource server** — ASP.NET Core validates tokens, does not issue them |
| User apps (WPF, MAUI, Blazor) | **Authorization Code + PKCE** (no implicit, no ROPC) |
| Server-to-server / integrations | **Client Credentials** grant, per-integration client |
| Self-issuing tokens | **Only** if a customer needs it, via **OpenIddict (OSS)** — and only after an ADR. **No Duende commercial.** |
| MFA | Enforced at the IdP, not in our app |

**Token validation (every request):** signature (JWKS, cached + rotated), `iss`, `aud`, `exp`/`nbf`, and required claims (`sub`, org). Clock skew ≤ 60s. Tokens are short-lived; refresh handled by the IdP flow in clients. Reject `alg=none` and unexpected algorithms (pin to IdP's).

**Token storage rules for clients (non-negotiable):**
| Client | Storage |
|---|---|
| WPF | Windows secure storage (DPAPI / Windows Credential Manager) |
| MAUI | `SecureStorage` (Keychain / Keystore) |
| Blazor (web) | **BFF pattern**: token stays server-side, browser holds an **HttpOnly, Secure, SameSite** cookie. **Never** an access token in `localStorage`/`sessionStorage`. |

---

## 2. Authorization (defense in depth)

Five layers, all enforced server-side. The client is never trusted for any of them.

```mermaid
graph TD
    T[Valid JWT] --> R[1. RBAC: role → permissions]
    R --> P[2. Permission check: e.g. inbound.receipt.post]
    P --> POL[3. Policy: composite rules + SoD]
    POL --> ORG[4. Organization scope check]
    ORG --> WH[5. Warehouse scope check]
    WH --> OBJ[6. Object-level authz: this record in caller's scope?]
    OBJ --> ALLOW[Allow]
```

| Layer | What it checks | Failure code |
|---|---|---|
| RBAC | user's roles resolve to a permission set (IdentityAccess) | — |
| Permission | endpoint requires a specific permission (`inventory.adjustment.post`) | `AUTH_FORBIDDEN_SCOPE` |
| Policy | composite/contextual rules incl. **Separation of Duties** | `APPROVAL_SELF_NOT_ALLOWED` |
| Org scope | resource `OrganizationId` ∈ caller's org claim | `TENANT_SCOPE_VIOLATION` |
| Warehouse scope | resource `WarehouseId` ∈ caller's assigned warehouses | `TENANT_SCOPE_VIOLATION` |
| Object-level | the specific row belongs to caller's org/warehouse (defeats IDOR) | `RESOURCE_NOT_FOUND` / `403` |

**Separation of permissions:** distinct verbs for `view` / `create` / `approve` / `post` / `reverse`. A user who can *create* an adjustment cannot necessarily *approve* or *post* it. See PERMISSIONS_MATRIX.

**Separation of Duties (examples):**
- An **Approver cannot approve an operation they created** (checked: `operation.createdBy != currentUser`).
- A **Receiving Officer cannot post inventory adjustments** (no `inventory.adjustment.post`).
- **Post** and **approve** of the same adjustment must be different principals where policy requires dual control.

**Never trust client-supplied `OrganizationId`/`WarehouseId`.** They are validated against token/scope claims on every call; a mismatch is a scope violation, not a 404-by-omission. EF global query filters add a belt-and-suspenders org filter so a missed check still cannot read cross-tenant rows.

---

## 3. Protection controls

| Control | Implementation |
|---|---|
| **Rate limiting** | ASP.NET Core rate limiter: per-client (token `sub`/client_id) + per-IP; stricter buckets on auth + bulk + write endpoints; `429` + `Retry-After` |
| **Input validation** | Validate at API boundary (shape/range/whitelist) AND domain invariants; reject unknown fields |
| **Mass-assignment protection** | Bind to explicit request DTOs only — never bind to Domain/EF entities; ignore/deny unmapped properties; server sets `OrganizationId`, ids, timestamps, status — client cannot |
| **Object-level authz (BOLA)** | Every by-id fetch filters by caller scope; out-of-scope id → 404/403, never leaks existence |
| **Function-level authz (BFLA)** | Every endpoint has an explicit permission attribute; default-deny (no `[Authorize]` = not reachable) |
| **Resource / size limits** | Max request body size, max collection size, pagination caps (API_GUIDELINES §5), timeouts |
| **File upload validation** | Whitelist extensions + verify **content-type by magic bytes** (not just header), size cap, filename sanitization, store outside webroot, **malware-scan hook** (pluggable AV/ICAP) before the file is usable |
| **CORS** | Restricted allow-list of known client origins; no `*` with credentials |
| **Transport** | HTTPS-only, HSTS (preload), TLS 1.2+; redirect http→https |
| **Secrets** | Secret manager (Key Vault / env-injected), **no secrets in source/appsettings**; key rotation supported; connection strings + signing keys rotated |
| **Logging hygiene** | Never log passwords, tokens, full JWTs, or PII; scrub before emit |
| **Local accounts** (only if OpenIddict adopted) | Account lockout, password policy, breach-list check — but MFA/lockout preferably delegated to IdP |
| **Security headers** | `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `X-Frame-Options`/frame-ancestors for any served UI |

---

## 4. Supply chain & pipeline security

| Stage | Control |
|---|---|
| Dependencies | CPM pinned versions; `dotnet list package --vulnerable` gate; renovate/dependabot with review |
| SAST | Static analysis + Roslyn security analyzers in CI (fail on high) |
| Secret scanning | Pre-commit + CI secret scanner |
| Container scanning | Image vulnerability scan on build; distroless/minimal base |
| SBOM | Generate SBOM (CycloneDX) per build, stored with the artifact |
| Tenant-leak tests | Automated tests that assert cross-org/cross-warehouse reads return 404/403 (part of integration suite) |

---

## 5. Audit log (tamper-evident, separate from app logs)

The audit log is a **security/compliance artifact**, physically separate from operational logs (its own `audit` schema, append-only, partitioned — see DATA_ARCHITECTURE §10).

| Field | Example |
|---|---|
| `actor_user_id` | 018f... |
| `actor_client_app` | WPF 3.2.1 / integration:erp-sync |
| `action` | `inventory.adjustment.post` |
| `entity_type` / `entity_id` | `adjustment` / 018f... |
| `before` / `after` (key values) | `{qty: 100}` → `{qty: 97}` |
| `organization_id` / `warehouse_id` | scope |
| `occurred_at_utc` | 2026-07-16T09:00:00Z |
| `ip_address` | 203.0.113.5 |
| `correlation_id` | b3f1... |
| `reason_code` / `reason` | `CYCLE_COUNT` / "recount variance" |
| `result` | success / denied / failed |

**Tamper evidence:** each entry stores a hash chained to the previous entry's hash (`prev_hash`, `entry_hash = H(prev_hash ‖ payload)`), giving an append-only chain where any retro edit breaks the chain. Table has INSERT/SELECT grants only. Denied and failed attempts are audited too (esp. scope violations and authz failures). Auditor role has read access; no one has update/delete.

---

## 6. OWASP API Security Top 10 (2023) → our controls

| # | Risk | Our control |
|---|---|---|
| API1 | Broken Object Level Authorization (BOLA) | Object-level scope check on every by-id access; EF org query filter; out-of-scope → 404. Tenant-leak tests (§4) |
| API2 | Broken Authentication | External OIDC, JWT validation (iss/aud/exp/sig/JWKS rotation), PKCE, short-lived tokens, no ROPC/implicit |
| API3 | Broken Object Property Level Authorization | Explicit request DTOs; mass-assignment denied; server owns ids/status/org; response field whitelists |
| API4 | Unrestricted Resource Consumption | Rate limiting, pagination + scan caps, request-size limits, async jobs for bulk, timeouts |
| API5 | Broken Function Level Authorization (BFLA) | Default-deny; per-endpoint permission attributes; role→permission via IdentityAccess; SoD policies |
| API6 | Unrestricted Access to Sensitive Business Flows | Idempotency keys, rate limits + anomaly limits on post/ship/adjust; approvals + dual control on sensitive flows |
| API7 | Server Side Request Forgery | Webhook/integration target URLs validated against allow-list; block internal IP ranges/metadata endpoints; no user-controlled fetch |
| API8 | Security Misconfiguration | HTTPS/HSTS, security headers, restricted CORS, no stack traces to clients, hardened images, config via secret manager |
| API9 | Improper Inventory Management | OpenAPI is the single source of truth; versioned surface; deprecated/sunset policy; only documented endpoints exposed; non-prod isolated |
| API10 | Unsafe Consumption of 3rd-party APIs | Validate + sanitize inbound integration/webhook data; signature verification; timeouts + circuit breakers on outbound calls |

## 7. OWASP Top 10 (2021) → our controls (condensed)

| # | Risk | Control |
|---|---|---|
| A01 Broken Access Control | see API1/API5; default-deny, scope checks, audit of denials |
| A02 Cryptographic Failures | TLS everywhere, at-rest encryption, secrets in vault, no weak alg, key rotation |
| A03 Injection | EF parameterized queries only; no string-concat SQL; input validation; output encoding in any UI |
| A04 Insecure Design | Threat modeling per module; immutable ledger; SoD; this document |
| A05 Security Misconfiguration | see API8 |
| A06 Vulnerable Components | SBOM, dependency + container scanning, CPM pinning |
| A07 Identification/Auth Failures | external IdP, MFA, lockout, short tokens |
| A08 Software & Data Integrity | signed artifacts, SBOM, signed webhooks, tamper-evident audit chain |
| A09 Logging/Monitoring Failures | structured logs, OTEL, audit log, alerting (OBSERVABILITY) — no PII/secrets logged |
| A10 SSRF | see API7 |

---

## 8. Non-negotiables (quick list)

1. No access token in browser storage — Blazor uses BFF + HttpOnly cookie.
2. No client-supplied org/warehouse trusted without scope check.
3. No binding to Domain/EF entities from requests (mass-assignment).
4. No stack traces / SQL / secrets to clients or logs.
5. Ledger and audit are append-only; corrections are new entries.
6. Default-deny authorization; every endpoint names its permission.
7. We never hand-roll OAuth; OpenIddict only after an ADR.
