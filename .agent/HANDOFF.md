# Handoff

**From:** Session 005 (PHASE-04, 2026-07-16) → **To:** next agent/developer

## State in one line
The immutable inventory ledger and rebuildable stock-balance projection are live and enforced by code and DB constraints. All stock changes flow through `MovementEngine`. Next is **PHASE-05 (Inbound & Putaway)**.

## What you are inheriting (on top of PHASE-03)
- `Inventory.Domain`: `InventoryTransaction` (immutable), `StockBalance` (buckets + invariant), `Lot`, `SerialUnit`, `Reservation`, `IdempotencyRecord`.
- `WarehousePlatform.Persistence.Inventory.MovementEngine` — the single posting path (receipt/issue/move/reserve/release/confirm/block/unblock/quarantine/adjust/reverse) with idempotency, optimistic concurrency (409 on conflict), negative-stock forbidden, lots/serials/FEFO.
- `InventoryReconciliation` — reconcile drift + rebuild the projection from the ledger.
- Endpoints under `/api/v1/inventory/*` (Idempotency-Key header, warehouse-scoped, permission-guarded).
- Migration `Inventory_Ledger` (6 tables, StockKey unique index, non-negative check constraint, PostgreSQL append-only trigger). ADR-0008.

## The rules that matter for PHASE-05+
- **Never write `stock_balances` directly and never post inventory rows by hand.** Call `MovementEngine`. It keeps the ledger append-only, maintains the projection, and enforces idempotency + concurrency.
- The ledger is append-only (code rule + DB trigger). Correct stock only by appending reversal movements.
- Every posting takes an `Idempotency-Key`; concurrent conflicts return 409 (retry is the caller's job for now).
- Enforce the **tracking-flag lock**: an item with any transaction must reject tracking-flag changes except via the controlled path — wire the real "has movements?" check in PHASE-05 (the placeholder is in `Item.SetTrackingFlags` / the tracking-flags endpoint).

## How to build & test
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```
Solution-level `dotnet test` mis-discovers under MTP — run projects individually (KI-002).

## Caveats / not done
- Docker unavailable locally: **3 tests skip** (live migration-apply, real-parallel reservation, DB-trigger immutability) — they run on CI. The deterministic two-context concurrency test covers the token locally.
- Adjust is increase-only for now; ETag/If-Match on balance reads and a negative-stock policy toggle are deferred; posting/rebuild performance not yet benchmarked. See NEXT_ACTIONS.

## Your first move
1. Run the session-start sequence in [AGENTS.md](../AGENTS.md) §2; confirm build + tests green.
2. If instructed, execute **PHASE-05** only. Plan: [docs/phases/PHASE-05.md](../docs/phases/PHASE-05.md). Inbound/putaway documents must post through `MovementEngine`.
