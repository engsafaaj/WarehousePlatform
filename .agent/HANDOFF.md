# Handoff

**From:** Session 002 (PHASE-01, 2026-07-16) → **To:** next agent/developer

## State in one line
The solution compiles, runs, and is tested. PHASE-01 is complete except two Docker-gated items. Next is PHASE-02 (Identity, Organizations & Security).

## What you are inheriting
- A 10-project modular-monolith skeleton (`WarehousePlatform.slnx`).
- ASP.NET Core 10 API: `/api/v1/ping`, `/health/live`, `/health/ready`, in-box OpenAPI 3.1, ProblemDetails, correlation-id middleware.
- EF Core 10 + Npgsql with a baseline migration (`platform_meta`); OpenTelemetry via ServiceDefaults.
- Central Package Management, analyzers, warnings-as-errors, and CI (`.github/workflows/ci.yml`).
- Tests: 18 passing, 1 Docker-gated skip.

## How to build & test
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```
Note: solution-level `dotnet test` mis-discovers under the Microsoft Testing Platform ("Zero tests ran") — run the projects individually as above. See KNOWN_ISSUES.

## What is NOT done / caveats
- **Docker was unavailable locally**, so: the `DatabaseMigrationTests` live-apply test **skipped** (it runs on CI), and the **Aspire AppHost was not built** (deferred — it is dev-orchestration only, not a runtime dependency).
- Architecture tests are **reflection-based** (ArchUnitNET isn't published under that id). They enforce Domain purity + no-generic-repository.
- Only the **reference Inventory module** exists; the other 14 modules are created when their phase needs them.

## Your first move
1. Run the session-start sequence in [AGENTS.md](../AGENTS.md) §2.
2. Confirm the build + tests are green locally (commands above).
3. If instructed, execute **PHASE-02** only. Plan: [docs/phases/PHASE-02.md](../docs/phases/PHASE-02.md). First steps: [NEXT_ACTIONS.md](NEXT_ACTIONS.md).
4. Do not implement inventory business logic before PHASE-04; never run more than one phase without an explicit instruction.

## Watch out for
- Keep Domain free of EF Core/ASP.NET Core/Npgsql — the architecture tests will fail the build otherwise.
- When you touch the DB, add migrations that apply from an empty database; do not auto-migrate on prod startup.
- Enforce Organization/Warehouse scoping and never trust client-supplied tenant IDs (PHASE-02 core concern).
