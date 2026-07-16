# Current Phase

## PHASE-02 — Identity, Organizations & Security Foundation — **COMPLETE (with Docker caveats)**

The anonymous skeleton is now a secured, multi-tenant platform.

### What was built
- **Modules**: IdentityAccess (User, Role, Permission, RolePermission, UserRole, UserWarehouseAccess, ServiceClient), Organizations (Organization), Audit (AuditLogEntry) — plus `BuildingBlocks.Application` (ICurrentUser, ITenantContext, Permissions catalog, DefaultRoles), `BuildingBlocks.Web` (auth, authorization, middleware), and `WarehousePlatform.Persistence` (`WarehouseDbContext`).
- **Authentication**: JWT resource-server validation (issuer/audience/signature/expiry/nbf, bounded skew, **alg=none rejected**), OIDC-configurable (`Jwt:Authority`/`Jwt:Audience`).
- **Authorization**: permission-based via a dynamic `perm:<permission>` policy provider; platform-admin bypass; warehouse-scoped access via `ICurrentUser.CanAccessWarehouse`; fallback policy requires an authenticated user (every endpoint is guarded or explicitly anonymous).
- **Tenant isolation**: EF global query filter on `OrganizationId` applied to all `ITenantOwned` entities from `ITenantContext`; client-supplied ids never trusted.
- **Audit**: immutable, insert-only `audit_log` written in the same transaction as the change it records.
- **Cross-cutting**: security headers, per-principal fixed-window rate limiting (429 + Retry-After), Problem Details (RFC 9457) with correlation id + code, correlation-id middleware.
- **Endpoints** (all permission-guarded): `/me`, `/permissions`, `/audit`, `/organizations` (GET/POST), `/users` (GET/GET{id}/POST/POST roles/PUT warehouse-access), `/roles` (GET/POST), `/service-clients` (GET/POST), `/warehouses/{id}/access-check`.
- **DB**: new EF migration for 9 snake_case tables; idempotent permission-catalog seeding; default system roles seeded per new organization.

### Evidence
- `dotnet build -warnaserror` → **0 warnings, 0 errors**.
- Tests → **41 passed, 1 skipped, 0 failed** (unit 11, architecture 6, integration 24 + 1 Docker-gated skip). Covers: authn hardening (expired/wrong-aud/bad-sig/alg-none), function-level authz (403), warehouse scope (403), tenant isolation (Org A ≠ Org B, forged id ignored), mass assignment, audit written + immutable, rate limit (429), endpoint-authz convention, `OrganizationId ⇒ ITenantOwned` convention, security headers.

### Quality Gate — PASSED except Docker-gated items
- [x] JWT validation hardened (alg-none rejected). [x] Every business endpoint has function-level authz. [x] Tenant + warehouse scope enforced centrally, proven by isolation tests. [x] Audit immutable + populated. [x] Problem Details + correlation id + security headers + rate limiting active. [x] No secrets; build clean; suite green.
- [~] Live migration-apply on real Postgres: DDL verified via idempotent script; Testcontainers test **skipped locally (no Docker)** — runs on CI.

Deviations recorded in [STATE.yaml](STATE.yaml), [ADR-0006](../docs/decisions/ADR-0006-tenancy-persistence-audit.md), [KNOWN_ISSUES.md](../docs/KNOWN_ISSUES.md).

---

## Next phase: PHASE-03 — Catalog & Warehouse Topology (NOT started)
Do not begin without an explicit instruction. Plan: [docs/phases/PHASE-03.md](../docs/phases/PHASE-03.md). First actions in [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md).
