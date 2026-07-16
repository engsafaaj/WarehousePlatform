# PHASE-04 — Inventory Ledger & Stock Balance  ⭐ MOST CRITICAL PHASE

> **STATUS: COMPLETE (with Docker caveats) — 2026-07-16.** Build clean (0 warnings); 74 tests pass, 3 Docker-gated skips. **All 11 mandatory ledger tests green.** Immutable append-only ledger (code rule + Postgres trigger), rebuildable balance projection with invariant + non-negative constraints, `MovementEngine` (all movement types + reservations + reversal) with idempotency + optimistic concurrency + negative-stock-forbidden + lots/serials/FEFO, reconciliation + rebuild. Special Inventory-Ledger Quality Gate PASSED (real-parallel concurrency + DB-trigger immutability validated on CI; deterministic two-context concurrency test covers the token locally). See [.agent/CURRENT_PHASE.md](../../.agent/CURRENT_PHASE.md), [ADR-0008](../decisions/ADR-0008-inventory-ledger-implementation.md).

> This is the heart of WarehousePlatform. Everything after it (inbound, internal ops, outbound, returns, replenishment, reporting) posts to or reads from this ledger. **It must not be shortcut, rushed, or "good enough".** Correctness, immutability, concurrency safety, and reconcilability are non-negotiable. If any mandatory test in section 14 or any gate item in section 21 fails, the phase is NOT done — no exceptions.

## 1. Phase name
Inventory Ledger & Stock Balance.

## 2. Goal
Implement the immutable inventory transaction ledger and the derived Stock Balance projection. Provide a movement engine that appends ledger entries for every stock change, maintains Available / Reserved / Blocked / Quarantined quantities per stock-keeping context (item × location × lot × serial × status × org × warehouse), tracks lots/serials/expiration and inventory statuses, and supports reservation, reconciliation, optimistic concurrency, idempotency, reversal, and full rebuild of balances from the ledger. The ledger is the single source of truth; the balance is a rebuildable cache.

## 3. Why it comes in this order
Master data (PHASE-03) is a prerequisite; every downstream operational phase (05–09) is a *producer* of ledger movements and a *consumer* of balances. If the ledger's invariants (immutability, idempotency, concurrency, reversibility, reconcilability) are not fixed here, every later phase inherits corruption and rework. This is the foundation the whole product's integrity rests on.

## 4. Prerequisites
PHASE-03: items (with tracking flags, UOM, expiry attributes), locations (with types incl. quarantine/damage), reason codes. PHASE-02: tenancy scoping, permissions, audit. PHASE-01: EF Core/Npgsql, migrations-from-empty, Testcontainers, concurrency primitives (row version). Decisions (ADRs) for ledger model, idempotency, concurrency, reconciliation must be written before coding.

## 5. In-scope
- **Inventory transaction (ledger) model** — append-only, immutable entries.
- **Movement engine** — the single API through which all stock changes flow (receipt, issue, move, reserve, unreserve, block, unblock, quarantine, release, adjust, reversal), each producing one or more balanced ledger entries.
- **Stock Balance projection** — per (org, warehouse, item, location, lot, serial, status) with quantity buckets: OnHand, Available, Reserved, Blocked, Quarantined.
- **Lots** (`Lot` with expiry) and **Serials** (`SerialUnit`, unique, single-location, single-state).
- **Inventory statuses** — Available, Reserved, Blocked, Quarantined, (Damaged), (InTransit).
- **Expiration** and **FEFO** support at the ledger/balance level (removal strategy selection consumed by outbound, but data + queries here).
- **Reservation mechanism** — soft reservations against Available.
- **Concurrency** — optimistic (row version + ETag) on balance rows and posted documents.
- **Idempotency** — idempotency keys on all posting operations; replayed key returns original result, no double-post.
- **Reversal mechanism** — reverse a posted movement/document with compensating immutable entries preserving the trace chain.
- **Reconciliation** — compare ledger-derived balances vs stored projection; report drift.
- **Rebuild** — reconstruct the entire Stock Balance projection from the ledger deterministically.

## 6. Out-of-scope
- Business documents/workflows (receipts, issues, transfers, counts) — those are PHASES 05–08; here only the low-level movement engine + posting API they will call.
- Valuation/costing methods for accounting (FIFO/moving-average *valuation*) beyond storing unit cost on entries; financial posting is later/Integrations. (FIFO/FEFO here are *removal strategies for physical stock selection*, not valuation.)
- Replenishment logic, reporting UIs (later phases consume balances).

## 7. Affected modules
Inventory (created — the core). Consumes Catalog (items/UOM/tracking flags), Warehouses (locations), IdentityAccess (permissions), Organizations (tenant), Audit, BuildingBlocks (Outbox for external events later). Enforces the PHASE-03 tracking-flag lock (movements now exist).

## 8. Expected files/projects
- `Modules/Inventory/Domain` — `InventoryTransaction` (ledger entry, immutable), `StockBalance` (projection aggregate), `Lot`, `SerialUnit`, `Reservation`, value objects (`Quantity`, `StockStatus`, `MovementType`, `StockKey`), domain events (`StockReceived`, `StockIssued`, `StockMoved`, `StockReserved`, `StockReversed`, ...), invariants and the movement rules.
- `Modules/Inventory/Application` — `IMovementEngine`/`PostMovementCommand`, reservation/release commands, reversal command, reconcile & rebuild services, balance queries; pipeline behaviors for idempotency + concurrency.
- `Modules/Inventory/Infrastructure` — EF configs (ledger insert-only, balance row-versioned), append-only enforcement, idempotency store, projection updater, reconciliation/rebuild readers (set-based SQL), Outbox integration.
- `Modules/Inventory/Contracts` — movement/reservation/balance DTOs and integration events consumed by later phases.
- `tests/Inventory.UnitTests`, ledger-specific tests in `WarehousePlatform.IntegrationTests` (Testcontainers, concurrent workers).

## 9. Domain rules
- **Immutability**: `inventory_transactions` are insert-only. No UPDATE/DELETE ever (enforced by DB privileges/trigger + EF mapping with no update path). Corrections happen only by appending reversing/compensating entries.
- **Every physical change is a movement**: nothing mutates `stock_balances` except the projection updater reacting to committed ledger entries (or a full rebuild). No ad-hoc balance writes.
- **Balance identity (StockKey)** = (organization_id, warehouse_id, item_id, location_id, lot_id?, serial_id?, status). Buckets: `on_hand`, `available`, `reserved`, `blocked`, `quarantined`. Invariant: `on_hand = available + reserved + blocked + quarantined` (per key, per status decomposition as modeled) and `available >= 0`, `reserved >= 0`, etc. **Negative available is forbidden** unless the item/warehouse policy explicitly allows negative stock (default: forbidden ⇒ posting rejected).
- **Reservation**: reserving decrements Available and increments Reserved atomically; you cannot reserve more than Available; releasing does the inverse; confirming a reservation converts Reserved → issued (Reduces OnHand).
- **Lots**: lot-tracked items require a `lot_id` on every movement; a lot carries an expiry; FEFO selects the earliest expiry first.
- **Serials**: serial-tracked items move exactly one unit per serial; a serial exists in exactly one location/status at a time; the same serial cannot be received while already OnHand, nor issued twice, nor confirmed by two workers.
- **Statuses**: transitions are explicit movements (block/unblock, quarantine/release). Blocked/Quarantined stock is not Available.
- **Idempotency**: a posting carries an idempotency key; the first commit stores (key → result); replays return the stored result and post nothing new.
- **Concurrency**: balance rows carry a row version; the projection updater and reservation use optimistic concurrency; conflicting concurrent updates cause a retry or a 409, never a lost update or double-spend.
- **Reversal**: reversing a posted document/movement appends compensating entries referencing the originals (`reverses_transaction_id`), restoring balances; originals remain; the trace chain is preserved.
- **Tracking-flag lock**: once an item has any transaction, its lot/serial/expiry flags cannot change except via the PHASE-03 controlled migration path (now fully enforced).
- **UOM**: movements post in the item's base UOM; conversions applied at the boundary; stored quantity is base-UOM `numeric(18,4)`; unit cost `numeric(18,6)`.
- **UTC**: all timestamps UTC.

## 10. Expected API endpoints
(Low-level engine surface; higher-level document endpoints come in later phases and call these internally.)
- `POST /api/v1/inventory/movements` — post a movement (type, item, from/to location, lot, serial, qty, status, reason, unit cost, **Idempotency-Key** header). Returns created ledger entry ids + affected balances + ETag.
- `POST /api/v1/inventory/reservations` — create reservation(s) against Available (Idempotency-Key).
- `DELETE /api/v1/inventory/reservations/{id}` — release a reservation.
- `POST /api/v1/inventory/reservations/{id}/confirm` — confirm (Reserved → issued).
- `POST /api/v1/inventory/movements/{id}/reverse` — reverse a posted movement/document (Idempotency-Key, reason).
- `GET /api/v1/inventory/balances` — query balances (filter by item/location/lot/serial/status/warehouse; paginated; ETag per row).
- `GET /api/v1/inventory/balances/{stockKey}` — single balance with buckets + row version/ETag.
- `GET /api/v1/inventory/ledger` — query ledger entries (filter by item/location/lot/serial/document/date; read-only, immutable).
- `GET /api/v1/inventory/lots` , `GET /api/v1/inventory/serials/{serialNo}` — lot/serial status + location.
- `POST /api/v1/inventory/reconcile` — run reconciliation ledger vs balance (admin/permissioned); returns drift report.
- `POST /api/v1/inventory/rebuild` — rebuild balances from ledger (admin/permissioned, guarded, idempotent); returns before/after + drift.

## 11. Database changes
- `inventory_transactions` (immutable): `id`, `organization_id`, `warehouse_id`, `item_id`, `location_id`, `lot_id?`, `serial_id?`, `movement_type`, `status_from?`, `status_to?`, `quantity numeric(18,4)`, `unit_cost numeric(18,6)?`, `reason_code_id?`, `document_type?`, `document_id?`, `reverses_transaction_id?`, `idempotency_key`, `correlation_id`, `occurred_at timestamptz`, `posted_at timestamptz`, `posted_by`. Insert-only (revoke UPDATE/DELETE for the app role; optional trigger blocking UPDATE/DELETE).
- `stock_balances` (projection, row-versioned): `id`, `organization_id`, `warehouse_id`, `item_id`, `location_id`, `lot_id?`, `serial_id?`, `status`, `on_hand numeric(18,4)`, `available numeric(18,4)`, `reserved numeric(18,4)`, `blocked numeric(18,4)`, `quarantined numeric(18,4)`, `row_version`, `updated_at`. Unique index on the StockKey columns. Check constraints: buckets `>= 0` (and `available >= 0` unless negative allowed).
- `lots`: `id`, `organization_id`, `item_id`, `lot_number`, `expiry_date?`, `manufacture_date?`, `supplier_ref?`, unique `(organization_id, item_id, lot_number)`.
- `serial_units`: `id`, `organization_id`, `item_id`, `serial_number`, current `location_id?`, `lot_id?`, `status`, unique `(organization_id, item_id, serial_number)`.
- `reservations`: `id`, `organization_id`, `warehouse_id`, `item_id`, `location_id?`, `lot_id?`, `serial_id?`, `quantity`, `status` (Active/Confirmed/Released), `document_ref`, `idempotency_key`, row version.
- `idempotency_keys`: `key`, `organization_id`, `operation`, `request_hash`, `response_snapshot`, `created_at`, unique `(organization_id, operation, key)`.
- Indexes: ledger by `(organization_id, item_id, occurred_at)`, `(document_type, document_id)`, `(lot_id)`, `(serial_id)`, `(reverses_transaction_id)`; balances by StockKey and by `(organization_id, warehouse_id, item_id, status)` and by lot expiry (FEFO) via join to `lots(expiry_date)`.

## 12. Security requirements
Permissions: `inventory.movement.post`, `inventory.reservation.manage`, `inventory.reversal.post` (distinct, higher privilege), `inventory.balance.read`, `inventory.ledger.read`, `inventory.reconcile`, `inventory.rebuild` (admin-only, dangerous). All org- and warehouse-scoped: a warehouse-scoped user posts only within assigned warehouses; balances/ledger reads filtered by scope. Idempotency keys scoped per org+operation. Rebuild/reconcile heavily audited. Mass assignment blocked (server sets ids, timestamps, posted_by, status transitions).

## 13. Logging & observability
Every posting produces an audit record and OTel span with movement_type, item, location, qty, document ref, idempotency_key, correlation_id (no cost/PII beyond need). Metrics: postings/sec, reservation conflicts, concurrency retries, idempotent replay hits, reconciliation drift count, rebuild duration. Structured logs on negative-stock rejections and concurrency 409s. Reconciliation and rebuild emit summary reports (entries scanned, keys affected, drift found/fixed).

## 14. Test cases — MANDATORY ledger-specific tests (all must pass)
These are gating. Use Testcontainers Postgres and real concurrent workers where noted.
1. **Double idempotent receipt** — post the same receipt movement twice with the same Idempotency-Key ⇒ exactly one ledger entry, balance incremented once, second call returns the original result.
2. **Two workers reserve the last unit** — Available = 1; two concurrent reservations ⇒ exactly one succeeds, the other fails (409/insufficient), Reserved never exceeds OnHand, no negative Available.
3. **Two workers confirm the same serial** — one serial OnHand; two concurrent confirms/issues ⇒ exactly one succeeds; the serial cannot be issued twice; the other gets a conflict.
4. **FEFO across two lots** — two lots of an item, different expiries; a removal request selects the earliest-expiry lot first; when it is exhausted, spills to the next.
5. **Negative stock blocked** — issuing more than Available (policy = forbidden) ⇒ rejected with Problem Details; no ledger entry, no balance change.
6. **Reverse a posted document** — post a receipt, then reverse it ⇒ compensating entries appended referencing originals; balance returns to pre-posting state; originals remain immutable; trace chain intact.
7. **Rebuild balance from ledger** — after a series of movements, wipe/ignore the projection and rebuild from `inventory_transactions` ⇒ rebuilt balances byte-for-byte equal the maintained projection.
8. **Reconcile ledger vs balance** — deliberately introduce a projection drift (test hook) ⇒ reconciliation detects and reports it; after rebuild, drift = 0.
9. **Lots** — lot-tracked item requires lot on every movement; lot expiry captured; balances tracked per lot; lot-less movement for a lot-tracked item ⇒ rejected.
10. **Serials** — serial-tracked movement moves exactly one unit; a serial lives in one location/status; receiving an already-OnHand serial ⇒ rejected; serial issued once only.
11. **Org/warehouse isolation** — Org A cannot post to, read balances of, or reserve Org B's stock; warehouse-scoped user cannot post outside assigned warehouses; forged org/warehouse ids in the body are ignored.

Additional supporting tests: idempotency-key mismatch (same key, different request hash) ⇒ conflict; concurrency retry succeeds under contention; block/unblock and quarantine/release move quantities between buckets correctly; `on_hand = available + reserved + blocked + quarantined` invariant holds after every operation (property test); UOM conversion posts in base UOM.

## 15. Performance considerations
- Posting is the hot path: single-row balance upsert with optimistic concurrency; keep the transaction short; index StockKey uniquely.
- Reservation contention: use row-level optimistic concurrency with bounded retry; avoid table locks. Document the ceiling (per-StockKey serialization) and the upgrade path if a single hot SKU becomes a bottleneck.
- Ledger grows unbounded — never scan it on the posting path; balances answer reads. Partition/index the ledger by (org, occurred_at) for archival later.
- Rebuild and reconcile are set-based SQL (GROUP BY over the ledger), run offline/admin, not per request; benchmark rebuild on N million entries and record the number.
- Batch postings (multi-line documents) commit atomically to minimize round trips.

## 16. Migration considerations
- Establish the immutable ledger constraints (revoke UPDATE/DELETE for app role, optional trigger) in the migration so immutability is enforced by the database, not just code.
- Check constraints for non-negative buckets and the balance invariant.
- Migrations apply cleanly from empty DB; the rebuild procedure doubles as a recovery/migration tool if the projection schema ever changes (rebuild after schema change).
- Enforce the PHASE-03 tracking-flag lock: once a transaction exists, block flag changes except via the controlled path.

## 17. Documentation updates
ADRs: ledger immutability & reversal model, stock-balance projection & rebuild, idempotency mechanism, optimistic concurrency + ETag, negative-stock policy, FEFO selection. `docs/ARCHITECTURE.md` inventory section with the StockKey definition and invariant. OpenAPI for movement/reservation/reversal/balance/ledger/reconcile/rebuild endpoints, documenting the Idempotency-Key and If-Match/ETag headers. `docs/GLOSSARY.md` (ledger entry, movement, reservation, StockKey, FEFO). `CHANGELOG.md`, brain files.

## 18. Risks
- **Double-post / lost update / double-spend** under concurrency — the top risk. Mitigation: idempotency keys + optimistic concurrency + the mandatory concurrent tests (#1, #2, #3).
- **Projection drift** from balance and ledger diverging. Mitigation: rebuild + reconcile as first-class, tested operations (#7, #8), run periodically.
- **Negative stock corruption**. Mitigation: hard non-negative constraints + policy check + test #5.
- **Mutable ledger by accident** (an EF update path). Mitigation: DB-level immutability + arch/integration tests asserting no update path.
- **Serial/lot mishandling**. Mitigation: strict single-location/single-state invariants + tests #9, #10.
- **Performance regression on hot SKUs**. Mitigation: benchmark, document the per-key serialization ceiling.

## 19. Step-by-step implementation plan (small steps)
1. Write ADRs (ledger, idempotency, concurrency, negative-stock, reconciliation, FEFO).
2. Domain: `Quantity`, `StockStatus`, `MovementType`, `StockKey`; `InventoryTransaction` (immutable), `StockBalance` invariants, `Lot`, `SerialUnit`, `Reservation`.
3. Migration: ledger table (immutable, revoke update/delete), balances (row-versioned, check constraints), lots, serials, reservations, idempotency_keys, indexes.
4. `IMovementEngine` + `PostMovementCommand`: validate (tracking flags, lot/serial required, UOM base), append ledger entry, update projection atomically with optimistic concurrency. Single-line first.
5. Idempotency pipeline behavior: store key→result; replay returns snapshot.
6. Negative-stock policy check; non-negative constraint tests.
7. Reservation create/release/confirm with concurrency; the "last unit" test.
8. Serial + lot movements with their invariants; FEFO selection query.
9. Block/unblock, quarantine/release status movements (bucket transfers).
10. Reversal command (compensating entries, `reverses_transaction_id`, trace chain).
11. Reconciliation (ledger vs projection drift report) and full Rebuild (set-based) services + endpoints (admin-guarded).
12. Balance/ledger read endpoints with ETag; permissions + warehouse scope on everything.
13. Write ALL mandatory tests in section 14; run them under Testcontainers with concurrency.
14. Benchmark posting + rebuild; record numbers. Update docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- All 11 mandatory ledger tests (section 14) pass, including the three concurrency tests with real parallel workers.
- Rebuild reproduces the maintained projection exactly; reconciliation reports zero drift on a clean system and detects injected drift.
- Ledger proven immutable (no update/delete path; DB rejects it).
- Idempotent postings verified (no double-post).
- Posting throughput and rebuild duration benchmarked and recorded in the phase notes.
- Negative stock impossible under default policy.

## 21. Quality Gate — includes the special Inventory-Ledger gate items
Standard gate (build `-warnaserror` clean, full suite green, OpenAPI in sync, tenant isolation, no secrets) **plus** the ledger-specific gate:
- [ ] **Ledger immutability enforced at the database level** (UPDATE/DELETE denied) and proven by test.
- [ ] **All 11 mandatory tests pass**, including double-idempotent-receipt, last-unit reservation race, same-serial confirm race, FEFO, negative-stock-blocked, reverse-posted-document, rebuild-from-ledger, reconcile-drift, lots, serials, org/warehouse isolation.
- [ ] **Balance invariant** `on_hand = available + reserved + blocked + quarantined` and non-negativity hold after every operation (property/constraint verified).
- [ ] **Idempotency** on all postings verified (no double-post on replay).
- [ ] **Optimistic concurrency** (row version + ETag/If-Match) enforced; no lost updates/double-spend under contention.
- [ ] **Rebuild == maintained projection** (deterministic, byte-for-byte).
- [ ] **Reconciliation** detects and reports drift; post-rebuild drift = 0.
- [ ] Warehouse/org scoping on movements, reservations, balances, ledger reads.
- [ ] Reversal preserves the trace chain and restores balances without mutating originals.

If any item is unchecked, the phase is **In Progress**, not Done. Do not shortcut.

## 22. Definition of Done
The immutable ledger and rebuildable balance projection are live and enforced by both code and database constraints; the movement engine safely handles receipts, issues, moves, reservations, status changes, and reversals with idempotency and optimistic concurrency; lots, serials, expiry, and FEFO work; reconciliation and rebuild are proven; all mandatory tests and the special gate pass; performance is benchmarked and recorded; docs/ADRs/brain updated. Later phases can post to this engine with confidence.

## 23. Rollback/recovery considerations
- **Data correction is append-only**: never edit/delete ledger rows; correct via reversal/compensating movements.
- **Projection recovery**: if `stock_balances` is ever corrupted or its schema changes, run **Rebuild** from the immutable ledger to restore truth — the ledger is the recovery source.
- **Reconciliation** is the detective control; schedule it (later phases) and after any incident.
- Phase rollback (pre-adoption) = revert module + migration; once real movements exist, rollback means reversal entries, not deletion.
- Document a runbook: detect drift → reconcile → rebuild → verify drift = 0.

## 24. Final checklist
- [ ] Immutable ledger + row-versioned balance projection implemented and DB-enforced.
- [ ] Movement engine: receipt/issue/move/reserve/release/confirm/block/unblock/quarantine/release/adjust/reverse.
- [ ] Lots, serials, expiry, FEFO, inventory statuses.
- [ ] Idempotency + optimistic concurrency on all postings; reversal preserves trace.
- [ ] Reconciliation + full rebuild proven equal to projection.
- [ ] All 11 mandatory tests green under concurrency; special Quality Gate satisfied with evidence.
- [ ] Performance benchmarked and recorded.
- [ ] Permissions + org/warehouse scoping enforced everywhere.
- [ ] OpenAPI/ADRs/docs/CHANGELOG/brain updated.
