# PHASE-06 — Internal Operations

## 1. Phase name
Internal Operations.

## 2. Goal
Implement stock movements and controls that happen inside and between warehouses without leaving the company: relocation, warehouse transfer (single- and multi-step request/approve/post/receive), reservation and allocation, basic replenishment, stock blocking/unblocking, status changes, scrap, cycle count and physical inventory, adjustments with approvals, and enforcement of the negative-stock policy — all via the ledger.

## 3. Why it comes in this order
Once stock is in the building (PHASE-05), it must be moved, counted, corrected, and controlled before it can be reliably picked and shipped (PHASE-07). Cycle count/adjustment and the negative-stock policy are prerequisites for trustworthy outbound.

## 4. Prerequisites
PHASE-04 (movements, reservations, statuses, reversal, idempotency), PHASE-05 (stock exists), PHASE-02 (permissions/approvals/scoping).

## 5. In-scope
- **Relocation** — move stock between locations in the same warehouse.
- **Warehouse transfer** — move stock between warehouses; multi-step: request → approve → post (ship) → receive; stock in transit status between post and receive.
- **Reservation & allocation** — reserve Available stock for a purpose; allocate reserved stock to specific locations/lots/serials.
- **Basic replenishment** — move stock from bulk/reserve locations to pick locations when below a simple min (full engine in PHASE-09).
- **Stock blocking/unblocking** and **status changes** (Available↔Blocked↔Quarantined per permissions).
- **Scrap** — remove damaged/expired stock with reason + approval.
- **Cycle count** (partial, recurring) and **physical inventory** (full count / stocktake) with variance capture.
- **Adjustments** (increase/decrease) with reason and approval workflow.
- **Negative-stock policy enforcement** — reject or allow per item/warehouse config.

## 6. Out-of-scope
- Outbound picking/packing/shipping (PHASE-07).
- Advanced replenishment rules (min/max/safety/reorder point) and suggestions — PHASE-09.
- Returns/quality disposition (PHASE-08).

## 7. Affected modules
InternalOperations (created), Replenishment (basic seed). Posts to Inventory. Consumes Warehouses, Catalog, IdentityAccess (approvals), Audit.

## 8. Expected files/projects
- `Modules/InternalOperations/{Domain,Application,Infrastructure,Contracts}` — `RelocationTask`, `WarehouseTransfer` (+ lines, status machine), `Reservation`/`Allocation` (thin over Inventory reservations), `StockAdjustment`, `ScrapOrder`, `CycleCount`, `PhysicalInventory`, `StatusChange`, approval workflow.
- Basic replenishment task generator in Replenishment.Application (min-threshold only).

## 9. Domain rules
- **Multi-step transfer**: `Requested → Approved → InTransit(posted/shipped) → Received(closed)`; posting decrements source and creates InTransit stock; receive converts InTransit to on-hand at destination; partial receive allowed; discrepancies (transit loss) require reason + adjustment.
- **Approvals**: adjustments and scrap above a configurable threshold require an approver distinct from the requester (segregation of duties).
- **Cycle count / physical inventory**: counting produces a variance = counted − system; posting the count creates an adjustment movement; blind count option hides system qty from the counter.
- **Negative-stock policy**: default forbidden; any operation that would drive Available below zero is rejected unless the item/warehouse explicitly allows negative (then flagged and audited).
- **Blocking**: blocked stock is not Available and cannot be picked; unblocking requires permission.
- **Scrap**: reduces on-hand with a scrap reason; irreversible except by reversal + re-adjustment.
- All movements idempotent and reversible via the ledger.

## 10. Expected API endpoints
- Relocation: `POST /api/v1/internal/relocations` (Idempotency-Key), `GET /api/v1/internal/relocations/{id}`.
- Transfers: `POST /api/v1/internal/transfers`, `POST .../{id}/approve`, `POST .../{id}/post`, `POST .../{id}/receive` (partial supported), `POST .../{id}/cancel`, `GET .../{id}`.
- Reservations/allocations: `POST /api/v1/internal/reservations`, `POST /api/v1/internal/allocations`, `DELETE .../{id}`.
- Blocking/status: `POST /api/v1/internal/stock/block`, `POST /api/v1/internal/stock/unblock`, `POST /api/v1/internal/stock/status-change`.
- Scrap: `POST /api/v1/internal/scrap` (Idempotency-Key), `POST .../{id}/approve`.
- Cycle count: `POST /api/v1/internal/cycle-counts`, `POST .../{id}/count`, `POST .../{id}/post` (creates adjustments).
- Physical inventory: `POST /api/v1/internal/physical-inventories`, `POST .../{id}/freeze`, `POST .../{id}/count`, `POST .../{id}/post`.
- Adjustments: `POST /api/v1/internal/adjustments`, `POST .../{id}/approve`, `POST .../{id}/post`.
- Basic replenishment: `GET /api/v1/internal/replenishment-tasks`, `POST .../{id}/complete`.

## 11. Database changes
Tables: `relocation_tasks`, `warehouse_transfers`, `warehouse_transfer_lines`, `stock_adjustments`, `adjustment_lines`, `scrap_orders`, `cycle_counts`, `cycle_count_lines`, `physical_inventories`, `physical_inventory_lines`, `status_changes`, `approvals`, `replenishment_tasks`. Approval threshold config per org/warehouse. InTransit represented via ledger status + a virtual in-transit location or status bucket. Variance columns `numeric(18,4)`. Links to ledger via `document_type`/`document_id`.

## 12. Security requirements
Permissions: `internal.relocate`, `internal.transfer.request/approve/post/receive`, `internal.adjustment.create/approve`, `internal.scrap.create/approve`, `internal.count.execute/post`, `internal.stock.block/unblock`, `internal.status.change`. Segregation of duties: approver ≠ requester enforced. Warehouse-scoped for both source and destination on transfers. All org/warehouse scoped; approvals and scrap audited.

## 13. Logging & observability
Audit all approvals, adjustments, scrap, blocks, status changes, and count variances (who/what/reason). OTel spans across transfer lifecycle. Metrics: adjustment count/value, scrap qty, cycle-count accuracy (matches/mismatches), transfer in-transit duration, negative-stock rejections.

## 14. Test cases
- Relocation moves stock between locations; balances follow; blocked stock cannot be relocated to a pick location if policy forbids.
- Multi-step transfer: request→approve→post creates InTransit and decrements source; receive credits destination; partial receive leaves remainder InTransit; transit loss handled via adjustment+reason.
- Approval SoD: requester cannot approve own adjustment/scrap above threshold ⇒ 403.
- Cycle count variance posts an adjustment movement equal to counted − system; blind count hides system qty.
- Negative-stock: adjustment/scrap that would drive Available < 0 (policy forbidden) ⇒ rejected; (policy allowed) ⇒ accepted + flagged.
- Block/unblock moves stock out of/into Available; blocked stock not pickable.
- Idempotent relocation/scrap; reversal restores balances.
- Basic replenishment task generated when pick location below min; completion moves stock reserve→pick.
- Tenant/warehouse isolation on all operations.

## 15. Performance considerations
Transfers and counts are multi-line — post atomically. Physical inventory freeze must not block the whole warehouse longer than necessary (freeze by zone/location scope). Count lists and replenishment tasks paginated. Variance computation set-based.

## 16. Migration considerations
New tables reference ledger/catalog/locations; no ledger schema change. InTransit modeled consistently with PHASE-04 statuses/locations. Approval thresholds seeded. Applies from empty DB.

## 17. Documentation updates
OpenAPI for internal-ops endpoints. ADR: multi-step transfer state machine, approval/SoD policy, negative-stock policy, cycle-count/physical-inventory posting. `docs/GLOSSARY.md`. `CHANGELOG.md`, brain files.

## 18. Risks
- **Segregation-of-duties bypass**. Mitigation: enforce approver≠requester + audit.
- **In-transit stock lost/double-counted**. Mitigation: explicit InTransit status, partial-receive reconciliation.
- **Adjustments used to hide shrinkage**. Mitigation: reason codes + approval + audit + variance metrics.
- **Negative stock via adjustment**. Mitigation: policy enforcement + constraints.

## 19. Step-by-step implementation plan
1. Relocation (same-warehouse move) + tests.
2. Warehouse transfer state machine (request/approve/post/receive, partial, cancel) with InTransit.
3. Reservation/allocation thin layer over Inventory reservations.
4. Blocking/unblocking + status changes.
5. Scrap with approval.
6. Adjustment with approval + SoD; negative-stock enforcement.
7. Cycle count (partial, blind option) + posting to adjustments.
8. Physical inventory (freeze/count/post).
9. Basic replenishment task generator (min threshold) + completion.
10. Permissions/scoping/OpenAPI; tests; docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- All internal movements post correctly to the ledger; balances consistent.
- Multi-step transfer lifecycle works with partial receive and transit-loss handling.
- Approvals + SoD enforced and audited.
- Cycle-count/physical-inventory produce correct variance adjustments.
- Negative-stock policy enforced.

## 21. Quality Gate
- [ ] All operations go through the movement engine; no direct balance writes.
- [ ] Transfer state machine + partial receive + in-transit correct.
- [ ] Approvals + SoD + negative-stock policy enforced and tested.
- [ ] Cycle count / physical inventory variance posting correct.
- [ ] Idempotency + reversal verified; warehouse/org scoping enforced.
- [ ] Build clean; suite green; OpenAPI in sync.

## 22. Definition of Done
Stock can be relocated, transferred (incl. multi-step), reserved/allocated, blocked, status-changed, scrapped, counted (cycle/physical), and adjusted with approvals and negative-stock enforcement, all posting idempotently and reversibly to the ledger and fully scoped/audited/tested. Ready for PHASE-07.

## 23. Rollback/recovery considerations
Corrections via reversal + compensating adjustment (append-only). Cancel an unposted transfer freely; a posted transfer is reversed. Physical-inventory posting is auditable and reversible. Phase rollback pre-adoption = revert module + migration.

## 24. Final checklist
- [ ] Relocation, transfer (multi-step), reservation/allocation.
- [ ] Blocking/status changes, scrap, adjustments with approval + SoD.
- [ ] Cycle count + physical inventory with variance adjustments.
- [ ] Negative-stock policy enforced; basic replenishment tasks.
- [ ] Idempotency/reversal/scoping; tests green; docs/ADR/CHANGELOG/brain updated.
