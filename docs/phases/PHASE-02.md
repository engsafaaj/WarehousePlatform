# PHASE-02 — Identity, Organizations & Security Foundation

> **STATUS: COMPLETE (with Docker caveats) — 2026-07-16.** Build clean (0 warnings); 41 tests pass, 1 Docker-gated skip. JWT auth (alg=none rejected), permission authorization, central tenant isolation (EF global filter), immutable audit, security headers, rate limiting, Problem Details all live and tested. Migration for 9 tables verified via idempotent SQL. Deviations: single `WarehouseDbContext` composition (ADR-0006); SQLite for functional tests (no Docker); live migration-apply test + Aspire/Keycloak deferred to Docker/CI; direct user permission grants, service-client rotation, user PATCH, org GET/PATCH deferred. See [.agent/CURRENT_PHASE.md](../../.agent/CURRENT_PHASE.md), [ADR-0006](../decisions/ADR-0006-tenancy-persistence-audit.md), [KNOWN_ISSUES.md](../KNOWN_ISSUES.md).

## 1. Phase name
Identity, Organizations & Security Foundation.

## 2. Goal
Turn the anonymous skeleton into a secured, multi-tenant platform: integrate external OIDC/JWT (Keycloak dev), model users and service clients, Organizations (tenants), roles and permissions, warehouse-scoped access, an audit foundation, and the cross-cutting web security stack (security headers, rate limiting, Problem Details, correlation ids). Prove isolation with authorization and tenant-isolation tests.

## 3. Why it comes in this order
Every later module reads/writes tenant-scoped data and must be permission-guarded. Establishing identity, tenancy scoping, and the authorization primitives now means all subsequent CRUD/operations inherit them, and isolation is testable from the first real entity onward. Audit and Problem Details must exist before business writes happen.

## 4. Prerequisites
PHASE-01 (host, DB, OTel, tests, CI). A running OIDC provider in dev (Keycloak via Aspire/compose) with a realm, clients, and test users. Decision recorded: Keycloak for dev; OpenIddict only if self-issuing; no Duende.

## 5. In-scope
- JWT resource-server auth (issuer/audience/JWKS validation); OIDC discovery config.
- IdentityAccess module: `User` (external subject mapping), `ServiceClient` (client-credentials), `Role`, `Permission`, `RoleAssignment`, `UserWarehouseAccess`.
- Organizations module: `Organization` (tenant), membership, org resolution from token/claim.
- Authorization: permission-based policies, resource/warehouse-scoped authorization handlers, an `IPermissionService`.
- Tenant context: `ICurrentUser`/`ITenantContext` resolved from JWT; `OrganizationId` ambient for queries.
- Cross-cutting web: security headers middleware, fixed/sliding-window rate limiting, Problem Details (RFC 9457), correlation id propagation.
- Audit foundation: append-only `audit_log` with actor, action, entity, org, correlation id, UTC timestamp; audit interceptor for sensitive writes.

## 6. Out-of-scope
- Catalog/inventory data (PHASE-03+).
- Fine-grained per-field authorization beyond object/function level.
- Self-service org signup / billing; SSO federation beyond one OIDC provider.
- Full audit querying UI/reporting (Reporting phase).

## 7. Affected modules
IdentityAccess, Organizations, Audit (created), plus BuildingBlocks.Web (security middleware) and Api (composition). Warehouses referenced only for `UserWarehouseAccess` foreign concept (table lives here, warehouse entities arrive PHASE-03).

## 8. Expected files/projects
- `Modules/IdentityAccess/{Domain,Application,Infrastructure,Contracts}` — user/role/permission/service-client aggregates, permission catalog, EF config, endpoints.
- `Modules/Organizations/{Domain,Application,Infrastructure,Contracts}` — organization aggregate, membership.
- `Modules/Audit/{Domain,Application,Infrastructure,Contracts}` — audit log entity, write API, EF interceptor.
- `BuildingBlocks.Web`: `SecurityHeadersMiddleware`, `CorrelationIdMiddleware`, `ProblemDetailsFactory`, `RateLimiting` setup, `TenantContextMiddleware`.
- `BuildingBlocks.Application`: `ICurrentUser`, `ITenantContext`, `PermissionRequirement`, `PermissionAuthorizationHandler`, `WarehouseScopeRequirement`.

## 9. Domain rules
- A `User` maps 1:1 to an external OIDC subject (`iss`+`sub`); local record stores profile + org membership, never a password.
- A user belongs to exactly one Organization in a token context (single active tenant per request); cross-org access is forbidden.
- Permissions are granular strings (e.g., `catalog.item.read`, `inventory.posting.reverse`); roles bundle permissions; effective permissions = union of assigned roles + direct grants.
- Warehouse-scoped roles restrict actions to `UserWarehouseAccess` warehouses; absence of scope = no warehouse-limited action allowed.
- `ServiceClient` authenticates via client-credentials and carries its own permission set and org.
- Audit entries are immutable (insert-only; no update/delete).

## 10. Expected API endpoints
- `GET /api/v1/me` — current principal, org, permissions, accessible warehouses.
- Organizations: `GET/POST /api/v1/organizations`, `GET/PATCH /api/v1/organizations/{id}` (platform-admin only).
- Users: `GET /api/v1/users`, `GET /api/v1/users/{id}`, `POST /api/v1/users` (provision/link external subject), `PATCH /api/v1/users/{id}` (activate/deactivate).
- Roles/permissions: `GET /api/v1/roles`, `POST /api/v1/roles`, `PATCH /api/v1/roles/{id}`, `GET /api/v1/permissions` (catalog), `POST /api/v1/users/{id}/roles`, `DELETE /api/v1/users/{id}/roles/{roleId}`.
- Warehouse access: `PUT /api/v1/users/{id}/warehouse-access`.
- Service clients: `GET/POST /api/v1/service-clients`, `POST /api/v1/service-clients/{id}/rotate` (rotate secret ref).
- Audit (read, admin/permissioned): `GET /api/v1/audit` (filter by entity/actor/date), added lightly here.

## 11. Database changes
Tables (all with `organization_id` except org itself and global permission catalog): `organizations`, `organization_members`, `users`, `roles`, `permissions`, `role_permissions`, `user_roles`, `user_direct_permissions`, `service_clients`, `user_warehouse_access`, `audit_log`. `audit_log` insert-only, indexed on `(organization_id, entity_type, entity_id)`, `(organization_id, occurred_at)`, `(correlation_id)`. Row version columns on mutable aggregates. Seed permission catalog and default roles (OrgAdmin, WarehouseManager, Operator, Viewer).

## 12. Security requirements
- Validate JWT: issuer, audience, signature via JWKS, expiry, nbf; bounded clock skew; reject `alg=none`.
- Every business endpoint carries an explicit permission policy (function-level authz). Object-level authz via warehouse/org handlers.
- Tenant scoping enforced centrally: `ITenantContext.OrganizationId` from token; EF global query filter on `organization_id`; body-supplied org/warehouse ids ignored for authorization.
- Security headers (HSTS, X-Content-Type-Options nosniff, frame-options/CSP, Referrer-Policy). CORS allow-list. Rate limiting on auth-sensitive and expensive endpoints. Secrets from env/user-secrets. No token/PII in logs.

## 13. Logging & observability
Correlation id per request (accept inbound `X-Correlation-Id`, generate if absent, echo in response and Problem Details). Auth outcomes logged (success/deny with permission + reason, no token). OTel spans tagged with `organization.id`, `user.id`, `permission`. Metrics: auth failures, rate-limit rejections, 401/403 counts.

## 14. Test cases
- **Authn**: expired/invalid-signature/wrong-audience token ⇒ 401 Problem Details; valid token ⇒ 200. `alg=none` rejected.
- **Function-level authz**: user without `roles.write` calling `POST /roles` ⇒ 403.
- **Object/warehouse scope**: warehouse-scoped operator acting on a non-assigned warehouse ⇒ 403.
- **Tenant isolation** (mandatory): user of Org A requesting Org B's user/role/audit by id ⇒ 404/403, never leaks; list endpoints return only Org A rows even with a forged `organizationId` in body/query.
- **Mass assignment**: cannot set `organizationId`/`id`/`isPlatformAdmin` via request body.
- **Audit**: creating/updating a role writes an immutable audit entry with actor/org/correlation id; audit rows cannot be updated/deleted via API.
- **Rate limiting**: exceeding the window ⇒ 429 Problem Details with `Retry-After`.
- **Correlation id**: inbound id echoed; generated when absent.

## 15. Performance considerations
Cache permission/role resolution per request (and short-lived per-user cache) to avoid N queries per authorization check. JWKS cached with rotation. EF global filter must use indexed `organization_id`. Rate limiter uses in-memory (dev) with a note to move to distributed store in PHASE-10/12.

## 16. Migration considerations
Introduce `organization_id` global query filter and its indexes now, before any tenant data exists, so later tables inherit the pattern. Seed data (permissions, default roles) via idempotent seeding migration/startup. Applies cleanly from empty DB.

## 17. Documentation updates
`docs/SECURITY_MODEL.md` filled (authn, authz layers, tenancy scoping, token storage rules, audit). ADRs: OIDC/JWT choice, permission model, tenancy scoping mechanism, audit immutability. OpenAPI security schemes documented. `CHANGELOG.md`, brain files.

## 18. Risks
- **Tenant leak** via a forgotten filter — highest risk. Mitigation: central EF global filter + arch test that every tenant entity has it + isolation tests.
- **Authz gaps** (endpoint shipped without a policy). Mitigation: convention test asserting every non-anonymous endpoint has an authorization policy.
- **Keycloak dev coupling**. Mitigation: standards-based OIDC discovery; provider swappable via config; document OpenIddict path.
- **Over-modeling permissions**. Mitigation: flat permission strings + roles, no dynamic policy engine now.

## 19. Step-by-step implementation plan
1. Add JWT bearer auth + OIDC discovery config; `ICurrentUser` from claims; `/api/v1/me`.
2. Add `ITenantContext` + `TenantContextMiddleware`; EF global query filter on `organization_id` in BuildingBlocks.Infrastructure.
3. Organizations module: aggregate, membership, endpoints (platform-admin), tenant resolution.
4. IdentityAccess: permission catalog + seed; roles; user provisioning/linking; role assignment; warehouse access.
5. Authorization: `PermissionRequirement`/handler, `WarehouseScopeRequirement`/handler; map policies to endpoints.
6. ServiceClient (client-credentials) support + rotation.
7. Cross-cutting web: security headers, rate limiting, correlation id, Problem Details wired through.
8. Audit module: immutable log + EF interceptor for sensitive writes; read endpoint.
9. Write authz + tenant-isolation + audit tests; convention/arch tests for policy coverage and global filter presence.
10. Update docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- `/api/v1/me` returns correct org, permissions, warehouses for a Keycloak-issued token.
- 100% of non-anonymous endpoints have an authorization policy (convention test).
- Tenant-isolation test suite green; forged org/warehouse ids ineffective.
- Audit entries written for all sensitive mutations; immutable.
- Security headers present on all responses; rate limiting returns 429 correctly.

## 21. Quality Gate
- [ ] JWT validation hardened (issuer/audience/signature/expiry; alg-none rejected).
- [ ] Every business endpoint has explicit function-level authorization.
- [ ] Tenant + warehouse scope enforced centrally and proven by isolation tests.
- [ ] Audit immutable and populated for sensitive writes.
- [ ] Problem Details + correlation id + security headers + rate limiting active.
- [ ] No secrets committed; build `-warnaserror` clean; full suite green.

## 22. Definition of Done
A caller must present a valid token and the right permission to do anything; all data access is org/warehouse-scoped and audited; the security stack (headers/rate limit/Problem Details/correlation id) is live; isolation and authorization tests pass. Ready for PHASE-03.

## 23. Rollback/recovery considerations
Auth can be toggled per-environment via config but must never be disabled in shared/staging. Rollback = revert module + migration; seeded roles/permissions re-seed idempotently. Document how to reset a locked-out OrgAdmin (break-glass service client, audited).

## 24. Final checklist
- [ ] OIDC/JWT integrated and validated.
- [ ] Users, service clients, orgs, roles, permissions, warehouse access modeled + endpoints.
- [ ] Central tenant scoping + global query filter + indexes.
- [ ] Security headers, rate limiting, Problem Details, correlation ids live.
- [ ] Audit foundation immutable and wired.
- [ ] Authorization + tenant-isolation tests green.
- [ ] Docs/ADR/CHANGELOG/brain updated.
