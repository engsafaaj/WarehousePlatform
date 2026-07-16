# Next Actions

Immediate, ordered next steps. This is **PHASE-02** — do not start without an explicit instruction.

## Carry-over from PHASE-01 (small, do opportunistically)
- **Aspire AppHost**: add `src/Bootstrap/WarehousePlatform.AppHost` (Aspire 13.x) orchestrating Postgres + the API + otel dashboard, once a Docker-capable environment is available. It is dev-orchestration only (not a runtime dependency), so it did not block PHASE-01.
- **Verify the Docker-gated test on CI**: confirm `DatabaseMigrationTests` actually runs (not skips) on GitHub Actions, proving migration-from-empty-DB against real Postgres.

## PHASE-02 — Identity, Organizations & Security Foundation
1. **Organizations module**: Organization aggregate + warehouse-scope model; OrganizationId as the tenant boundary (shared-DB row scoping per ADR-0003/data-arch).
2. **AuthN**: wire `Microsoft.AspNetCore.Authentication.JwtBearer` as a resource server validating an external OIDC provider (Keycloak in dev). Authorization Code + PKCE for user apps, Client Credentials for S2S. No token issuance built here.
3. **AuthZ**: permission-based + policy-based authorization; Organization scope + Warehouse scope handlers; never trust client-supplied Org/Warehouse IDs. Seed the initial role→permission matrix from [docs/PERMISSIONS_MATRIX.md](../docs/PERMISSIONS_MATRIX.md).
4. **Audit foundation**: tamper-evident audit log entity/service, separate from application log.
5. **Hardening**: security headers middleware, rate limiting, ProblemDetails error-code catalog wiring, correlation-id already in place.
6. **Tests (with the code)**: authorization tests + tenant-isolation tests (org A cannot see org B; warehouse A cannot see warehouse B) — these are mandatory scenarios S13/S14.

## Pending decisions to resolve when relevant
- Client SDK generator: Kiota vs NSwag (ADR before PHASE-11).
- Self-hosted OIDC issuance via OpenIddict — only if a self-issuing requirement appears.
- Tenant isolation strategy refinement — only if SaaS multi-tenancy is pursued.

## Reminders
- One phase per session. Tests with code. Quality Gate before advancing.
- Run tests with `dotnet run --project <test-project>` (MTP). Update all memory files + CHANGELOG at session end.
