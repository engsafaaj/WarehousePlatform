# Handoff

**From:** Session 003 (PHASE-02, 2026-07-16) → **To:** next agent/developer

## State in one line
The platform is secured and multi-tenant: JWT auth, permission authorization, central tenant isolation, and an immutable audit trail are live and tested. PHASE-02 is complete except one Docker-gated test. Next is PHASE-03 (Catalog & Warehouse Topology).

## What you are inheriting (on top of PHASE-01)
- Modules: `IdentityAccess`, `Organizations`, `Audit`; shared `BuildingBlocks.Application` / `BuildingBlocks.Web`; and `WarehousePlatform.Persistence` with the single `WarehouseDbContext`.
- JWT resource-server auth (configurable via `Jwt:Authority`/`Jwt:Audience`), permission policies (`perm:<permission>`), warehouse scope, tenant global query filter, immutable `audit_log`, security headers, rate limiting, Problem Details + correlation ids.
- Endpoints: `/me`, `/permissions`, `/audit`, `/organizations`, `/users` (+roles, +warehouse-access), `/roles`, `/service-clients`, `/warehouses/{id}/access-check`.
- EF migration `Security_IdentityOrganizationsAudit` (9 snake_case tables); idempotent permission-catalog seeding; per-org default roles.

## How to build & test
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```
Solution-level `dotnet test` mis-discovers under MTP — run projects individually (KI-002).

## The rules that matter for PHASE-03
- **Any new tenant-owned entity MUST implement `ITenantOwned`** — it is then auto-filtered, and the convention test `Every_entity_with_an_organization_id_is_tenant_owned` fails the build if you forget.
- Keep Domain projects free of EF/ASP.NET/Npgsql (architecture tests enforce it).
- Every new endpoint needs an explicit permission policy (`.RequirePermission(...)`) or `.AllowAnonymous()`; add new permissions to `Permissions` in `BuildingBlocks.Application`.
- Migrations must apply from an empty DB (verify via `dotnet ef migrations script --idempotent`); don't auto-migrate in prod.

## Caveats / not done
- **Docker unavailable locally**: the Testcontainers live-migration test skips (runs on CI); the Aspire AppHost and a real Keycloak dev realm are not set up yet.
- Functional tests use **SQLite in-memory** with minted test JWTs (no Docker). A SQLite-only `DateTimeOffset`→ticks converter is applied in `WarehouseDbContext` (Postgres uses `timestamptz` natively).
- Deferred: direct per-user permission grants, service-client secret rotation, user PATCH, organization GET-by-id/PATCH. See NEXT_ACTIONS.

## Your first move
1. Run the session-start sequence in [AGENTS.md](../AGENTS.md) §2 and confirm build + tests green.
2. If instructed, execute **PHASE-03** only. Plan: [docs/phases/PHASE-03.md](../docs/phases/PHASE-03.md).
3. Do not implement inventory ledger logic before PHASE-04; never run more than one phase without an explicit instruction.
