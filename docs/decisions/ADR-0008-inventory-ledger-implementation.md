# ADR-0008 — Inventory ledger implementation: immutability, projection, idempotency, concurrency, negative-stock, FEFO

- Status: Accepted
- Date: 2026-07-16
- Implements: ADR-0004 (inventory ledger principle). Relates: ADR-0006 (tenancy), ADR-0007 (catalog).

## Context
PHASE-04 builds the heart of the system. This ADR records the concrete decisions the implementation commits to.

## Decisions

1. **Immutable ledger + rebuildable projection.** `inventory_transactions` is append-only. The
   `WarehouseDbContext.SaveChanges` throws if any transaction row is Modified/Deleted (code-level, like
   `audit_log`); the Postgres migration additionally installs a trigger that raises on UPDATE/DELETE
   (DB-level enforcement, active on Postgres/CI; SQLite tests rely on the code-level rule).
   `stock_balances` is a *projection* maintained only by the movement engine; it can be **rebuilt**
   deterministically from the ledger, and **reconciled** against it (drift report).

2. **StockKey = (org, warehouse, item, location, lot?, serial?).** Status is NOT part of the key; instead
   each balance row carries buckets `on_hand, available, reserved, blocked, quarantined` with the
   invariant `on_hand = available + reserved + blocked + quarantined`, all `>= 0`. (The phase text listed
   status in the key *and* buckets; buckets are the status decomposition — chosen for a single row per
   physical key and a checkable invariant.) Status-changing movements (block/quarantine/reserve) move
   quantity between buckets and leave `on_hand` unchanged; receipt/issue/adjust/confirm change `on_hand`.

3. **Negative stock forbidden by default.** Issue/reserve/block/quarantine fail (Problem Details,
   no ledger entry, no balance change) when they would drive `available` below zero. A per-item/warehouse
   "allow negative" policy is a future toggle; default is forbidden, enforced in the domain and by a
   `available >= 0` check constraint (Postgres).

4. **Idempotency.** Every posting carries an `Idempotency-Key`. `idempotency_keys(org, operation, key)`
   stores a request hash + response snapshot. Replay with the same key+hash returns the stored response
   and posts nothing; same key with a different hash ⇒ 409. Scoped per org+operation.

5. **Optimistic concurrency.** `stock_balances` carries an integer `Version` concurrency token. The engine
   loads → applies → saves; a concurrent conflict raises `DbUpdateConcurrencyException`, which the engine
   retries a bounded number of times (reload + re-validate) and otherwise surfaces as 409. This prevents
   lost updates / double-spend (e.g. two workers reserving the last unit — exactly one succeeds).

6. **Reversal.** Reversing a posted movement appends compensating entries referencing the original via
   `reverses_transaction_id`, restoring balances. Originals are never mutated; the trace chain is preserved.

7. **Lots & serials.** Lot-tracked items require a `lot_id` on every movement; lots carry expiry; **FEFO**
   selects earliest expiry first (query provided here; consumed by outbound in PHASE-07). Serial-tracked
   movements move exactly one unit; a `serial_unit` exists in one location/status at a time; receiving an
   already-on-hand serial, or issuing it twice, is rejected.

8. **UOM & precision.** Movements post in the item's base UOM; quantity is `numeric(18,4)`, unit cost
   `numeric(18,6)`. All timestamps UTC.

9. **Engine placement.** The movement engine, idempotency store, and reconcile/rebuild services live in
   `WarehousePlatform.Persistence` (the composition/infrastructure layer that owns `WarehouseDbContext`),
   consistent with prior phases; `Inventory.Domain` holds the entities and their invariants. No
   single-implementation interface is introduced for the engine.

## Consequences
- The ledger is the source of truth and the recovery source (rebuild). Correctness is enforced by domain
  invariants, code-level immutability, and (on Postgres) DB constraints/triggers.
- Concurrency safety is provable deterministically (version-token conflict) and, on Docker/CI, under real
  parallel workers.

## Test-environment note
Docker is unavailable on the current dev machine. Deterministic tests (idempotency, negative-stock,
reversal, rebuild, reconcile, lots, serials, isolation, invariant, and a two-context optimistic-concurrency
conflict) run on SQLite in-memory. Real-parallel concurrency and DB-trigger immutability are covered by
Testcontainers tests that **skip** locally and run on CI.
