# Next Actions

The immediate, ordered next steps. This is PHASE-01 — **do not start without an explicit instruction.**

## PHASE-01 — Solution Bootstrap

1. **Create the solution** `WarehousePlatform.sln` and the `src/` layout (Clean/Hexagonal per module). Suggested first projects:
   - `src/Api/WarehousePlatform.Api` (ASP.NET Core 10 Web API host, `/api/v1`, health, in-box OpenAPI)
   - `src/BuildingBlocks/*` (shared kernel: Result/Error types, Problem Details, correlation id, idempotency, concurrency primitives)
   - `src/AppHost/WarehousePlatform.AppHost` (Aspire 13.x — dev orchestration: Postgres, cache, Keycloak dev, worker, otel dashboard)
   - `src/Modules/Inventory/*` skeleton (Domain/Application/Infrastructure/Contracts) as the reference module shape
   - `tests/` projects: Domain unit, Application unit, Integration (Testcontainers Postgres), Architecture (ArchUnitNET), Api functional
2. **Central Package Management** is already scaffolded in [Directory.Packages.props](../Directory.Packages.props) — wire projects to it (versionless PackageReference). Confirm latest patch versions at pin time.
3. **Analyzers & standards**: confirm [.editorconfig](../.editorconfig) and [Directory.Build.props](../Directory.Build.props) apply; treat-warnings-as-errors on.
4. **Health endpoints**: `/health/live`, `/health/ready` with dependency checks; OpenTelemetry wiring (logs/metrics/traces).
5. **Initial migration**: one minimal EF Core migration that applies cleanly from an empty PostgreSQL database (e.g. a `__schema_meta` or a first small table), proving the migration path.
6. **CI pipeline (initial)**: restore → build (warn-as-error) → unit tests → architecture tests. Add more stages in later phases.
7. **Verify**: `dotnet restore && dotnet build -warnAsError && dotnet test` all pass; API runs locally; OpenAPI document is served. Record results in SESSION_LOG.

## Pending decisions to resolve when relevant
- Client SDK generator: Kiota vs NSwag (ADR before PHASE-11).
- Self-hosted OIDC issuance via OpenIddict — only if a self-issuing requirement appears (ADR-0003 sub-decision).
- Tenant isolation strategy refinement — only if SaaS multi-tenancy is pursued.

## Reminder
One phase per session. Tests with code. Quality Gate before advancing. Update all memory files + CHANGELOG at session end.
