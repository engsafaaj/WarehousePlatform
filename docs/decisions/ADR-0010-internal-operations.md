# ADR-0010 — Internal operations: transfer state machine, approvals/SoD, counts, negative-stock policy

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0004 / ADR-0008 (inventory ledger), ADR-0006 (tenancy)

## Context
PHASE-06 adds the operations that move, correct, and control stock inside and between warehouses:
relocation, warehouse transfer, reservation/allocation, blocking/status changes, scrap, cycle count,
physical inventory, adjustments with approvals, basic replenishment, and the negative-stock policy. All of
it must post through `MovementEngine` (no direct balance writes) and stay tenant/warehouse scoped.

## Decisions

1. **Every stock change posts through `MovementEngine`.** `InternalOperationsService` (in `Persistence`,
   like `InboundService`) orchestrates: relocation = `Move`; transfer ship = `Issue`, transfer receive =
   `Receipt`; scrap = `Issue`; status changes = `Block/Unblock/Quarantine/ReleaseQuarantine`; reservation =
   the engine's `Reserve/Release`. Multi-step postings run in one DB transaction with per-line idempotency
   keys (e.g. `transfer:{id}:ship:line:{lineId}`), mirroring `InboundService`.

2. **Signed adjustments split by sign.** The engine only accepts positive quantities and its `Adjust` path is
   increase-only. So a positive delta posts an `Adjust`; a negative delta posts an `Issue` from the location
   (which honours the negative-stock policy). This covers both stock adjustments and count variances. Reversal
   handles either movement type.

3. **Multi-step transfer is a document state machine; in-transit is a document state, not a stock bucket.**
   `Requested → Approved → InTransit → Received` (+ `Cancelled` while unposted). Shipping issues the full line
   quantity from the source warehouse; receiving posts a receipt at the destination (partial allowed). The
   in-transit quantity per line = `shipped − received`; an unreceived remainder on close is a **transit loss**
   recorded with a reason (no extra movement — the stock already left the source). This avoids inventing a
   fake transit location or adding an `InTransit` balance bucket (which would change the PHASE-04 projection).

4. **Approvals are embedded on the document; SoD is enforced in the domain.** Adjustments and scrap carry
   `RequestedBySubject`/`ApprovedBySubject`. `Approve(subject)` rejects `subject == requester`
   (`internal.sod_violation` → HTTP 403). Whether approval is *required* is a per-warehouse quantity threshold
   (`Warehouse.ApprovalThresholdQty`, default 0 ⇒ any movement needs approval); posting above the threshold
   without approval fails `internal.approval_required` (→ 409). No generic `approvals` table.

5. **Cycle count and physical inventory are one aggregate.** `StockCount` with a `CountKind` discriminator;
   physical inventory adds a `Freeze` step. Lines snapshot the system quantity; counting records the counted
   quantity; variance = counted − system drives the signed adjustment. A **blind** count hides the system
   quantity in responses.

6. **Negative-stock policy: captured now, DB floor deferred.** `Warehouse.AllowNegativeStock` + the
   `internal.negativestock.manage` permission + a policy endpoint ship, and the engine honours the flag in its
   balance logic. But PHASE-04's `ck_stock_balances_non_negative` DB constraint (the critical ledger floor)
   still forbids persisting a negative balance, so an allow-negative movement is rejected cleanly with
   `inventory.negative_stock_forbidden` (→ 409) rather than an exception. **Relaxing the DB floor to actually
   permit negative balances is deferred** (KI-005): it changes a critical PHASE-04 invariant and warrants its
   own decision. The default (forbidden) path is fully enforced at both engine and DB level.

## Consequences
- Internal operations inherit every ledger guarantee (immutability, idempotency, concurrency, non-negativity).
- Transfers, adjustments, counts and scrap are all reversible via the append-only ledger.
- Approver ≠ requester is enforced and audited; approval thresholds are per-warehouse config.
- The allow-negative capability is one migration away (relax the CHECK) with the app layer already wired.

## Deviations from the PHASE-06 plan (§10/§11)
- **Status changes** post directly through the engine; the ledger entry is the record — no `status_changes`
  table.
- **Allocation** = a reservation at a specific StockKey (location + optional lot); reuses the Inventory
  `Reservation` — no separate `allocations` table.
- **Cycle count + physical inventory** unified into `stock_counts`/`stock_count_lines` (one aggregate) instead
  of four tables.
- **Approvals** embedded on documents — no polymorphic `approvals` table.
- **Basic replenishment** has no rules table: the generator tops up existing pick-location balances that are
  below a supplied `minQty` from a bulk/storage location. The min/max/reorder engine is PHASE-09.
- Reverse endpoints exist for relocation/scrap/adjustment (to satisfy §14 "reversal restores balances");
  transfers have no reverse endpoint (correction of a posted transfer is via the generic ledger reversal).

## Alternatives considered
- **In-transit as a stock bucket / fake transit location**: rejected — changes the PHASE-04 projection or
  invents phantom locations; the document-state model is simpler and keeps balances honest.
- **Generic approvals + status-change tables**: rejected as speculative structure (AGENTS.md §5). Embed on the
  document; the ledger already records status shifts.
- **Relax the non-negative DB floor now**: deferred — it weakens the critical ledger invariant globally and is
  the user's call, not a side effect of this phase.
