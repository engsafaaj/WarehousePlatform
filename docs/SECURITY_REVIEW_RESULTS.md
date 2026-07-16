# Security Review Results — OWASP API Security Top 10 (2023)

Status: PHASE-10 (Release Candidate). Date: 2026-07-16. Scope: the ASP.NET Core Web API surface (PHASES 01–09).

This is a design-and-code walkthrough of the API against the OWASP API Security Top 10. Items marked
**Runtime-gated** require a Postgres/staging environment (Docker) to exercise under load/failure and are
verified in CI, consistent with the 3 Docker-gated tests.

| ID | Risk | Control in this platform | Status |
|----|------|--------------------------|--------|
| **API1** | Broken Object Level Authorization | Central tenant isolation — every `ITenantOwned` entity gets an EF global query filter on `OrganizationId`; warehouse scope (`CanAccessWarehouse`) on warehouse-bound ops; object-level checks. Client-supplied org/warehouse ids are never trusted (taken from the JWT). Tenant-isolation tests exist per module. | **Pass** |
| **API2** | Broken Authentication | External OIDC; ASP.NET Core is a JWT resource server. `alg=none` rejected; signature/issuer/audience/lifetime validated; wrong-signature/expired/wrong-audience tokens rejected (AuthenticationTests). | **Pass** |
| **API3** | Broken Object Property Level Authorization (mass assignment) | Request DTOs (records) are separate from domain entities; domain state changes only via factories/guarded methods; `OrganizationId` is set from context, never bound from the body. | **Pass** |
| **API4** | Unrestricted Resource Consumption | Pagination hard-capped (reports `Take(500)`, list endpoints bounded); rate limiting middleware (PHASE-02, RateLimitTests). Distributed limiter for multi-instance is **runtime-gated** (PHASE-12). | **Pass** (single-instance) |
| **API5** | Broken Function Level Authorization | Every business endpoint declares `RequirePermission(...)`; the fallback authorization policy requires authentication. Function-level tests assert 403 without the permission (e.g. SoD, substitution, recall). | **Pass** |
| **API6** | Unrestricted Access to Sensitive Business Flows | Idempotency-Key on all posting/sensitive ops (movement, receipt, dispatch, disposition, relocation, scrap…); approvals + segregation of duties on adjustments/scrap; negative-stock forbidden by default. | **Pass** |
| **API7** | Server-Side Request Forgery | `OutboundUrlGuard` validates webhook/integration URLs (http(s) only; rejects loopback, private 10/172.16-31/192.168, link-local 169.254 incl. the cloud metadata endpoint). DNS-rebinding-resistant egress is a deployment concern. | **Pass** (app-layer) |
| **API8** | Security Misconfiguration | Security-headers middleware; Problem Details (RFC 9457) everywhere with stable codes, correlation/trace ids, and **no stack traces to clients**; HTTPS assumed at the edge. | **Pass** |
| **API9** | Improper Inventory Management | OpenAPI 3.1 is the published contract (`/openapi/v1.json`); URL versioning `/api/v1`; endpoint surface catalogued in `API_REFERENCE.md`. | **Pass** |
| **API10** | Unsafe Consumption of APIs | Webhooks signed (HMAC-SHA256) with a replay window; outbound URLs allow-listed. Resilient integration HTTP clients (timeout/retry) are **runtime-gated** (hosted). | **Partial** (signing + SSRF in; resilient client deferred) |

## Additional controls
- **CSV-injection safety**: `Csv.Escape` neutralises formula-injection (`= + - @`) per OWASP guidance; used by exports.
- **Audit trail**: immutable, insert-only `AuditLogEntry` written in the same transaction as auditable changes; `SaveChanges` rejects modify/delete.
- **Ledger immutability**: `InventoryTransaction` is append-only (code guard + Postgres trigger); corrections are reversals.
- **Secrets**: none in the repo; passwords/tokens/PII never logged; webhook secrets never logged (at-rest column encryption is a deployment concern).

## Runtime-gated verifications (CI / staging)
Tenant isolation under concurrency, rate-limiter effectiveness under load, TLS/CORS config, and the resilient
integration client are validated in a Docker/staging environment (load & failure tests, PHASE-10 §14).

## Outcome
No unresolved high/critical findings at the code/design layer. Runtime-gated items are tracked for CI/staging
verification before production (PHASE-12).
