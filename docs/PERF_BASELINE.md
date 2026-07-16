# Performance Baseline — Release Candidate

Status: PHASE-10 (RC). Date: 2026-07-16.

Actual throughput/latency numbers require a **representative dataset (millions of ledger rows)** on
PostgreSQL in a staging environment. That is **runtime-gated** (Docker/staging, not available in the local dev
box), consistent with the 3 Docker-gated tests. This document records the method, the hot paths, the index
coverage already in place, and the SLO targets to confirm on staging.

## Hot paths to profile
1. **Movement posting** (`MovementEngine.PostMovementAsync`) — the single write path for all stock changes.
2. **Allocation / removal-strategy selection** (`OutboundService.SelectRemovalAsync`) — currently in-memory over candidate balances.
3. **Reservation** (`ReserveAsync`/confirm/release) under contention (optimistic concurrency → 409).
4. **Reports** (stock card, movements, below-min) — read over the ledger + projection.
5. **Reconcile / rebuild** (`InventoryReconciliation`) — full-ledger scan; must stay acceptable at scale.

## Index coverage already in place (no speculative indexes added)
- `inventory_transactions`: `(org, item, occurred_at)`, `(document_type, document_id)`, `lot_id`, `serial_id`, `reverses_transaction_id`.
- `stock_balances`: unique StockKey `(org, wh, item, location, lot, serial)`, `(org, wh, item)`, non-negative CHECK.
- `lots`: `(org, item, lot_number)` unique, `(item, expiry_date)` (near-expiry/FEFO).
- `serial_units`: `(org, item, serial_number)` unique.
- Per-module status indexes `(org, wh, status)` on documents; `idempotency` unique `(org, operation, key)`.

These cover the report filters (item, date range, warehouse, document, lot/serial) and the trace queries.

## SLO targets to confirm on staging (PHASE-12 gates)
| Path | Target (p95) | Notes |
|------|-------------|-------|
| Movement post | < 50 ms | single row + projection update in one txn |
| Allocation (single order) | < 150 ms | FIFO/FEFO selection + reservations |
| Report (stock card / below-min) | < 200 ms | capped at 500 rows |
| Reconcile (per org) | minutes-scale acceptable | offline/admin op; batch |

## Known optimisation candidates (measure before changing — AGENTS.md §5)
- `SelectRemovalAsync` and the replenishment/below-min loops compute per-item in memory; move to set-based SQL or a materialized read-model **if** measured hot at scale (ADR-0013 records the ceiling).
- Reporting materialized views (rebuildable from the ledger) for heavy KPI aggregates — deferred until history depth demands them.

## Method
Seed a representative dataset, capture before/after numbers for each optimisation here, and confirm ledger
invariants (idempotency, optimistic concurrency, non-negative stock, tenant isolation) hold under concurrency
via the load-test suite (`tests/WarehousePlatform.LoadTests`, runtime-gated). Post-load reconciliation drift
must be **0** (asserted locally on SQLite by `ReleaseCandidateHardeningTests`).
