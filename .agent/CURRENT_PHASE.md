# Current Phase

## PHASE-03 — Catalog & Warehouse Topology — **COMPLETE (with Docker caveats)**

The master data the inventory ledger depends on now exists.

### What was built
- **Catalog module**: `Item` (SKU, EN/AR names, status, tracking flags, shelf-life/storage/hazard/ABC attributes) owning barcodes, UOM conversions, and packaging levels; `Category` (tree), `UnitOfMeasure`, `ReasonCode` (typed, deactivate-not-delete).
- **Warehouses module**: `Warehouse`, `Zone`, `Location` (type + optional aisle/rack/level/bin address + capacity + pick/receive flags), `Dock`.
- **~30 endpoints** (all permission-guarded): uoms, categories (+cycle-checked PATCH), items (list/get/create + barcodes + tracking-flags + uom-conversions + packaging-levels), reason-codes, warehouses + nested zones/locations/docks (warehouse-scoped writes), imports/items (CSV), exports/items (CSV).
- **Star UOM model** (each alt UOM → base, cycle-free); **optional topology depth** (address segments on location); **tracking-flag lifecycle** (dedicated `catalog.item.tracking.change` permission; PHASE-04 adds the "no movements" guard).
- **Injection-safe CSV** import/export (`Csv` helper — sanitizes leading `= + - @`), per-row import validation that doesn't abort the job.
- New EF migration (11 snake_case tables) with SKU/barcode/location-code uniqueness and `numeric(18,6)`/`(18,4)` precision.
- Fixed a Guid-key child-insert concurrency bug (`ValueGeneratedNever` applied to all Guid keys).

### Evidence
- `dotnet build -warnaserror` → **0 warnings, 0 errors**.
- Tests → **60 passed, 1 skipped, 0 failed** (unit 19 incl. CSV, architecture 6, integration 35 + 1 Docker-gated skip). Covers: duplicate SKU/barcode/location → 409, UOM conversion validation, tracking-flag permission + apply, category cycle → 400, import per-row errors, export injection sanitization, catalog tenant isolation, catalog & topology authorization (403), warehouse-scoped topology writes.

### Quality Gate — PASSED except the Docker-gated live-migration test
- [x] Uniqueness (barcode, SKU, location) at DB + API. [x] UOM validation rejects bad conversions. [x] Tracking-flag rule (free now; controlled endpoint; guard placeholder for PHASE-04). [x] Import/export permissioned, validated, injection-safe. [x] Warehouse-scoped topology authz; tenant isolation proven. [x] Build clean; suite green; migration DDL verified.
- [~] Live migration-apply on real Postgres: DDL verified via script; Testcontainers test **skipped locally (no Docker)** — runs on CI.

Deviations in [STATE.yaml](STATE.yaml) and [ADR-0007](../docs/decisions/ADR-0007-catalog-topology.md).

---

## Next phase: PHASE-04 — Inventory Ledger & Stock Balance (NOT started)
**The most critical phase — do not shortcut.** Do not begin without an explicit instruction. Plan: [docs/phases/PHASE-04.md](../docs/phases/PHASE-04.md) (note the stricter Inventory-Ledger Quality Gate). First actions in [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md).
