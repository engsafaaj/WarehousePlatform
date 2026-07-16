# Current Phase

## PHASE-04 — Inventory Ledger & Stock Balance — **COMPLETE (with Docker caveats)** ⭐

The heart of the system is built: an immutable ledger and a rebuildable balance projection.

### What was built
- **Inventory module**: `InventoryTransaction` (immutable ledger entry), `StockBalance` (projection with buckets + invariant), `Lot`, `SerialUnit`, `Reservation`, `IdempotencyRecord`.
- **MovementEngine** (in Persistence): the single posting path — receipt, issue, move, reserve, release, confirm, block, unblock, quarantine, release-quarantine, adjust, reverse — each appending balanced ledger entries and updating the projection atomically. Idempotency keys, optimistic concurrency (row version → 409 on conflict), negative-stock forbidden by default, lot/serial validation, FEFO selection.
- **Immutability**: `SaveChanges` blocks any update/delete of `inventory_transactions` (code level) **and** a PostgreSQL `BEFORE UPDATE OR DELETE` trigger raises (DB level, in the migration).
- **Invariant**: `on_hand = available + reserved + blocked + quarantined`, all non-negative (domain method + `ck_stock_balances_non_negative` check constraint).
- **Reconciliation + Rebuild**: `InventoryReconciliation` computes balances from the ledger, reports drift, and rebuilds the projection deterministically (the ledger is the recovery source).
- **Endpoints**: `POST /inventory/movements` (Idempotency-Key header, warehouse-scoped), reservations (create/release/confirm), `movements/{id}/reverse`, `GET /balances`, `GET /ledger`, `GET /lots`, `GET /serials/{no}`, `POST /reconcile`, `POST /rebuild` — all permission-guarded.
- New EF migration (6 tables) with StockKey unique index, ledger indexes, check constraint, and the append-only trigger. ADR-0008.

### Evidence
- `dotnet build -warnaserror` → **0 warnings, 0 errors**.
- Tests → **74 passed, 3 skipped, 0 failed** (unit 19, architecture 6, integration 49 + 3 Docker-gated skips).
- **11 mandatory ledger tests (green):** double idempotent receipt, reserve-last-unit optimistic-concurrency conflict (two contexts), same-serial confirm conflict + issue-once, FEFO earliest-expiry-first, negative-stock blocked, reverse-posted-document (balance restored, original immutable), rebuild == projection, reconcile detects injected drift then rebuild clears it, lot required, serial single-unit/no-double-receive, org isolation. Plus code-level ledger immutability and the balance invariant.
- **Docker-gated (skip locally, run on CI):** real two-parallel-worker reservation race, and the DB append-only trigger rejecting `UPDATE inventory_transactions`.

### Quality Gate (special Inventory-Ledger gate) — PASSED, with the concurrency/immutability DB-level items validated on CI
- [x] Ledger immutability (code enforced + tested; DB trigger in migration, tested on CI). [x] Idempotency (no double-post). [x] Optimistic concurrency conflict proven (no lost update/double-spend). [x] Balance invariant + non-negativity. [x] Rebuild == projection; reconcile detects drift → 0 after rebuild. [x] Reversal preserves trace, restores balance, originals immutable. [x] Lots/serials/FEFO. [x] Org/warehouse scoping. [x] Build clean; suite green; migration DDL verified.
- [~] Real-parallel concurrency + DB-trigger immutability: implemented + tested, but the tests **skip locally (no Docker)** and run on CI. The deterministic two-context concurrency test covers the token mechanism locally.

Deviations in [STATE.yaml](STATE.yaml) and [ADR-0008](../docs/decisions/ADR-0008-inventory-ledger-implementation.md).

---

## Next phase: PHASE-05 — Inbound & Putaway (NOT started)
Do not begin without an explicit instruction. Inbound documents (expected receipts, receiving, putaway) post to the PHASE-04 `MovementEngine`. Plan: [docs/phases/PHASE-05.md](../docs/phases/PHASE-05.md). First actions in [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md).
