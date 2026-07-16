# Handoff

**From:** Session 004 (PHASE-03, 2026-07-16) → **To:** next agent/developer

## State in one line
The master data for the ledger exists: items (with tracking flags, barcodes, UOM conversions, packaging), categories, UOMs, reason codes, and the warehouse topology (warehouses/zones/locations/docks) — all permission- and tenant-guarded, with CSV import/export. Next is **PHASE-04 (Inventory Ledger — the critical phase)**.

## What you are inheriting (on top of PHASE-02)
- Modules `Catalog` and `Warehouses` (domain only; configs/endpoints live in Persistence/Api as before).
- ~30 endpoints; new EF migration `Catalog_WarehouseTopology` (11 snake_case tables); 9 new permissions.
- Star UOM model; optional topology depth (aisle/rack/level as location address segments); tracking-flag lifecycle via `POST /items/{id}/tracking-flags` (permission `catalog.item.tracking.change`).
- Injection-safe `Csv` helper; string-enum JSON on the API.

## How to build & test
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```
Solution-level `dotnet test` mis-discovers under MTP — run projects individually (KI-002).

## Critical things for PHASE-04
- **This is the most important phase; do not shortcut it.** It has a stricter Quality Gate (concurrency, idempotency, reversal, negative-stock, balance-rebuild, ledger↔balance reconciliation, lots, serials, org/warehouse isolation — all must pass).
- The ledger is **immutable, append-only**; the Stock Balance is a **rebuildable projection**. Never a bare quantity field.
- **Enforce the tracking-flag lock now**: `SetTrackingFlags` currently applies directly; PHASE-04 must add the "item has movements ⇒ block/only-controlled" guard (the domain method and endpoint are already in place, permission-gated).
- New tenant entities must implement `ITenantOwned`. Guid keys are `ValueGeneratedNever` (set globally in `WarehouseDbContext`).
- Use `numeric(18,4)` for quantity and `numeric(18,6)` for cost/conversions (precision already established for catalog).

## Caveats / not done
- Docker unavailable locally: live-migration test skips (runs on CI); Aspire AppHost not set up.
- Functional tests use SQLite in-memory. Deferred: item PATCH/DELETE, category delete rules, warehouse PATCH, async import jobs, Excel export. See NEXT_ACTIONS.

## Your first move
1. Run the session-start sequence in [AGENTS.md](../AGENTS.md) §2; confirm build + tests green.
2. If instructed, execute **PHASE-04** only. Plan: [docs/phases/PHASE-04.md](../docs/phases/PHASE-04.md).
