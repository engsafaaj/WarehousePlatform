# ADR-0011 — Outbound: removal strategy, dispatch posting, substitution, serial completeness

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0004 / ADR-0008 (inventory ledger), ADR-0010 (internal operations)

## Context
PHASE-07 adds the outbound flow: issue orders, allocation by removal strategy, picking (full/partial/short
with backorders), substitution, packing, dispatch (issuing stock), proof of delivery and reversal — all
posting through `MovementEngine`, tenant/warehouse scoped, with expired/quarantined stock blocked and serial
completeness enforced. Advanced picking (wave/cluster/zone) is out of scope (backlog, PHASE-13).

## Decisions

1. **Removal strategy is distinct from valuation and lives on the order line.** Each `IssueOrderLine` carries
   a `RemovalStrategy` (`Fifo` by earliest receipt `occurred_at`, `Fefo` by lot expiry). The selector queries
   the `Available` balances (which already exclude reserved/blocked/quarantined) joined to lots, **excludes
   expired lots**, orders by the strategy, and greedily takes chunks. It computes in memory over candidate
   balances — fine for current scale; index by item+expiry / item+receipt-time later. Cost valuation is a
   separate concern (not implemented here).

2. **Allocation reserves through the engine; the allocation IS the pick unit.** A non-serial allocation holds
   a `Reserve` (Available→Reserved) at a specific location/lot. A shortfall (not enough stock) creates a
   `Backorder`. There is no separate pick-task table — picking operates on allocations.

3. **Dispatch = release the reservation, then issue.** Rather than `ConfirmReservation`, dispatch calls
   `ReleaseReservation` (Reserved→Available) then `Issue` (Available→out) with `DocumentType="Dispatch"`. This
   keeps reversal uniform (reverse the Dispatch-document `Issue` entries to re-credit) and needs **no engine
   change**. A short pick ships only the picked quantity; the released remainder returns to Available and the
   backorder (created at pick) carries the outstanding demand. Dispatch is idempotent at the document level
   (an already-dispatched order replays its dispatch) and atomic (one DB transaction). Serial-tracked units
   are issued directly (qty 1) with `DocumentType="Dispatch"`.

4. **Serial completeness gate.** A serial-tracked line's allocations are qty-1 placeholders; the serial and
   location are captured at pick. Dispatch is **blocked** unless every serial-tracked allocation of the order
   is picked with a valid serial (`outbound.serial_incomplete`). Expired allocated lots are also blocked at
   dispatch (`outbound.expired_stock`).

5. **Substitution is pre-allocation, line-level, gated.** Requires the elevated `outbound.substitute`
   permission (function-level authz) plus a policy check (the substitute item must exist and be Active) plus a
   reason; the original item, reason and actor are recorded on the line (`SubstitutedFromItemId` /
   `SubstituteReason` / `SubstitutedBySubject`) — that record is the audit trail. Substituting an
   already-allocated line is rejected.

6. **Transfer-shipment orders do not double-issue.** An order of type `TransferShipment` links to a PHASE-06
   `WarehouseTransfer` (which already issues the stock at ship); its dispatch posts **no** ledger issue.

## Consequences
- Outbound inherits every ledger guarantee (immutability, idempotency, concurrency, non-negativity).
- Dispatch and reversal are uniform and reversible via the append-only ledger.
- FIFO/FEFO honoured; expired/quarantined/blocked stock never allocated or shipped; serials complete before ship.

## Deviations from the PHASE-07 plan (§8/§10/§11)
- Module is `Outbound.Domain` only; the service lives in `Persistence` (consistent with Inbound/Internal ops).
- **The allocation is the pick unit** — no `pick_tasks`/`pick_task_lines` tables.
- **No `substitutions` table** — substitution is recorded on the order line.
- **PoD is embedded on `dispatches`** — no `proof_of_delivery` table; `shipments`/`dispatches` merged into one.
- Removal-strategy config is per order line (not a separate config table).
- Substitution path is `POST /issue-orders/{id}/lines/{lineId}/substitute` (pre-allocation) rather than under
  `pick-tasks`, and there is no order `PATCH` (deferred).
- Transfer-shipment coordination is partial: dispatch does not issue; the reservation lifecycle for a
  transfer-shipment order is left to the transfer (documented; full coordination deferred).

## Alternatives considered
- **`ConfirmReservation` for dispatch**: rejected — its ledger entry is tied to the reservation
  (`DocumentType="Reservation"`), so dispatch reversal could not find it uniformly, and the engine had no
  reversal case for it. Release+Issue is uniform and needs no engine change.
- **Per-item substitute-allowed flag / substitutions table**: rejected as extra structure; the elevated
  permission + active-item policy + on-line record cover "policy + permission + audited".
- **Wave/cluster/zone picking**: explicitly out of scope (single-order picking only) — backlog PHASE-13.
