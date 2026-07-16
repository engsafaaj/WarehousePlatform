# ADR-0009 — Inbound: tolerance policy, blind receiving, putaway suggestion, atomic posting

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0008 (inventory ledger)

## Context
PHASE-05 adds receiving and putaway. Decisions on how receipts validate quantities, how they post to the
ledger, and how putaway targets are suggested.

## Decisions

1. **Tolerance is per expected-receipt line.** Each `ExpectedReceiptLine` carries `under`/`over` tolerance
   fractions (default 0). A goods-receipt line against it must satisfy
   `expected*(1-under) <= received <= expected*(1+over)`. Outside tolerance is rejected unless the caller
   holds `inbound.receive.tolerance.override` (a distinct elevated permission) and supplies a reason; the
   override is audited. **Blind receipts** (no expected doc) skip tolerance but still require item, location,
   tracking data, and a reason.

2. **All receiving posts through `MovementEngine`, never direct balance writes.** Posting a goods receipt
   runs inside a single database transaction: each line posts a `Receipt` movement (base UOM), and
   inspection-routed lines additionally post a `Quarantine` movement so the stock lands **Quarantined, not
   Available** (released later by PHASE-08). Per-line idempotency keys (`receipt:{id}:line:{lineId}`) plus a
   document-level `Posted` status make posting idempotent; the surrounding transaction makes it atomic
   (all lines or none). Correction is by **reversal** only (append-only ledger).

3. **Putaway is suggest-then-confirm.** Posting a (non-inspection) receipt line creates a `PutawayTask`
   moving stock from the receiving location to storage. A rule-based suggestion picks a storage/pick
   location in the warehouse (pluggable; the current rule is "first active receivable storage location");
   suggestions never auto-execute. Completion posts a `Move` movement via the engine.

4. **Tracking-flag lock is now enforced.** With the ledger live, an item that has any inventory transaction
   may not change its lot/serial/expiry flags except via the controlled tracking-change operation, which now
   checks "does the item have movements?".

## Consequences
- Receiving inherits every ledger guarantee (immutability, idempotency, concurrency, non-negativity).
- Quarantine routing produces non-available stock via a normal status movement — no special-case balance.
- Atomic multi-line posting relies on an explicit DB transaction wrapping the per-line engine calls.

## Alternatives considered
- **Direct balance writes for speed**: rejected — bypasses ledger invariants.
- **Global tolerance config**: rejected in favor of per-line (simpler override path, per-supplier later).
- **Auto-putaway on receipt**: rejected — putaway is confirm-driven (operator scans the target).

## Deferred
ASN (advance ship notice) is optional and deferred to the integrations/backlog; expected receipts cover the
inbound-planning need for now.
