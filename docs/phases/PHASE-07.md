# PHASE-07 — Outbound, Picking, Packing & Shipping

## 1. Phase name
Outbound, Picking, Packing & Shipping.

## 2. Goal
Implement the outbound flow: issue orders (internal consumption / project / department / transfer-shipment), allocation, single-order picking with partial/short pick and backorders, policy-controlled substitute items, packing into packages, staging, shipping/dispatch with documents and proof of delivery, and reversal. Apply FIFO and FEFO **removal strategies** (distinct from valuation), block shipping of expired/quarantined stock, and enforce serial completeness before shipping.

## 3. Why it comes in this order
Outbound consumes everything before it: stock received (05), positioned and counted (06), and the ledger's reservation/removal mechanics (04). It is the last core operational flow before hardening. Advanced picking (wave/cluster/zone) is deliberately deferred.

## 4. Prerequisites
PHASE-04 (reservations, FEFO, statuses, reversal), PHASE-05/06 (stock present and positioned). PHASE-02 permissions/scoping.

## 5. In-scope
- `IssueOrder` types: internal consumption, project, department, transfer-shipment (ties to PHASE-06 transfer).
- Allocation of Available stock to order lines (respecting FIFO/FEFO removal strategy).
- **Picking** (single order): pick tasks, full pick, **partial picking**, **short pick**, **backorders** for shortfalls.
- **Substitute item** — allowed only by policy + permission; audited.
- **Packing** — pack picked stock into `Package`(s) with contents; packing validation.
- **Staging** — move packed goods to a staging/dock location.
- **Shipping/dispatch** — dispatch document, carrier info, dispatch posting (issues stock from ledger), **proof of delivery** capture.
- **Reversal** of allocation/pick/dispatch.
- **Removal strategies**: FIFO and FEFO selection at allocation/pick (separate from cost valuation).
- Guards: block shipping expired or quarantined stock; **serial completeness check** before ship.

## 6. Out-of-scope
- **Advanced picking: wave, cluster, zone picking — explicitly out of scope (backlog, PHASE-13).**
- Carrier rate shopping / label/manifest integrations (Integrations/backlog).
- Sales order / customer master / invoicing (external / backlog).
- Route optimization, load planning.

## 7. Affected modules
Outbound (created). Posts to Inventory (reservations, issues). Consumes Catalog, Warehouses, InternalOperations (transfer-shipment link), Quality (expiry/quarantine flags), IdentityAccess, Audit.

## 8. Expected files/projects
- `Modules/Outbound/{Domain,Application,Infrastructure,Contracts}` — `IssueOrder` (+ lines), `Allocation`, `PickTask`, `Package`, `Shipment`/`Dispatch`, `ProofOfDelivery`, removal-strategy selector (FIFO/FEFO), substitute policy, backorder handling, posting/reversal handlers.

## 9. Domain rules
- Allocation reserves Available stock per line using the configured **removal strategy** (FIFO by receipt/occurred_at, FEFO by lot expiry); expired and quarantined/blocked stock are never selected.
- **Short pick** records picked < allocated; the shortfall generates a **backorder** (new demand) or reduces the order per policy.
- **Substitute item** requires substitute-policy allowance + `outbound.substitute` permission + reason; audited; the substitute must satisfy the demand semantics.
- **Serial completeness**: for serial-tracked lines, every unit shipped must have a captured serial; dispatch is blocked until serials for the shipped quantity are complete and valid (OnHand, correct location/status).
- **Expiry/quarantine block**: an attempt to allocate/pick/ship expired or quarantined stock is rejected.
- Dispatch posting issues stock from the ledger (Reserved/OnHand → out) atomically and idempotently; proof of delivery is captured post-dispatch.
- Reversal appends compensating movements (re-crediting stock) and preserves the trace chain.
- Transfer-shipment issue orders coordinate with the PHASE-06 transfer's InTransit lifecycle (no double issue).

## 10. Expected API endpoints
- Issue orders: `GET/POST /api/v1/outbound/issue-orders`, `GET/PATCH /api/v1/outbound/issue-orders/{id}`, `POST .../{id}/allocate`, `POST .../{id}/cancel`.
- Picking: `GET /api/v1/outbound/pick-tasks`, `POST .../pick-tasks/{id}/pick` (full/partial/short, Idempotency-Key), `POST .../pick-tasks/{id}/substitute` (policy+permission).
- Backorders: `GET /api/v1/outbound/backorders`, `POST .../backorders/{id}/release`.
- Packing: `POST /api/v1/outbound/issue-orders/{id}/packages`, `POST .../packages/{id}/pack`, `GET .../packages/{id}`.
- Staging/shipping: `POST /api/v1/outbound/issue-orders/{id}/stage`, `POST .../{id}/dispatch` (Idempotency-Key), `GET .../dispatches/{id}`, `POST .../dispatches/{id}/reverse`.
- Proof of delivery: `POST /api/v1/outbound/dispatches/{id}/proof-of-delivery`.
- Documents: `GET /api/v1/outbound/dispatches/{id}/document` (dispatch note payload).

## 11. Database changes
Tables: `issue_orders`, `issue_order_lines`, `allocations`, `pick_tasks`, `pick_task_lines`, `backorders`, `packages`, `package_contents`, `shipments`/`dispatches`, `dispatch_lines`, `proof_of_delivery`, `substitutions`. Removal-strategy config per item/order. Serial capture on pick/dispatch lines. Links to ledger via `document_type`/`document_id`. Indexes by order status, item, dispatch date.

## 12. Security requirements
Permissions: `outbound.issueorder.write`, `outbound.allocate`, `outbound.pick`, `outbound.substitute` (elevated), `outbound.pack`, `outbound.dispatch`, `outbound.dispatch.reverse`, `outbound.pod.capture`. Warehouse-scoped picking/dispatch. Substitution and reversal audited. Org/warehouse scoping on all reads/writes. Idempotency on pick/dispatch.

## 13. Logging & observability
Audit allocation, substitution, short picks, dispatch, reversal, PoD. OTel spans order→pick→pack→dispatch. Metrics: order cycle time, pick accuracy, short-pick rate, backorder rate, fill rate, dispatch count, expired/quarantined block rejections, serial-completeness failures.

## 14. Test cases
- Allocation uses FEFO (earliest expiry first) and FIFO per config; never selects expired/quarantined/blocked stock.
- Full pick vs partial pick vs short pick: short pick generates a backorder; balances reflect only picked qty.
- Substitute item: without permission/policy ⇒ 403/rejected; with both ⇒ accepted + audited.
- Serial completeness: dispatch of serial-tracked line without all serials ⇒ blocked; with complete valid serials ⇒ succeeds.
- Expiry/quarantine block: attempt to ship expired or quarantined stock ⇒ rejected.
- Dispatch posting issues stock idempotently (same key ⇒ one issue); reversal re-credits stock, originals immutable.
- Transfer-shipment order coordinates with PHASE-06 transfer without double issue.
- Backorder release re-allocates when stock available.
- Tenant/warehouse isolation across the flow.

## 15. Performance considerations
Allocation strategy queries indexed by item + expiry (FEFO) / receipt time (FIFO). Pick task lists paginated. Dispatch posts multi-line atomically. Removal-strategy selection avoids scanning the full ledger (uses balances + lot expiry). Document generation async if heavy.

## 16. Migration considerations
New tables reference ledger/catalog/locations; no ledger schema change. Removal-strategy config seeded. Serial capture columns consistent with PHASE-04 serial model. Applies from empty DB.

## 17. Documentation updates
OpenAPI for outbound endpoints. ADR: removal strategy (FIFO/FEFO) vs valuation separation, substitution policy, serial-completeness rule, backorder handling. Note in `docs/SCOPE.md` that wave/cluster/zone picking is backlog. `docs/GLOSSARY.md`, `CHANGELOG.md`, brain files.

## 18. Risks
- **Shipping expired/quarantined stock**. Mitigation: hard block at allocation/pick/ship + tests.
- **Incomplete serial shipment**. Mitigation: serial-completeness gate before dispatch.
- **Double issue** on retries or transfer coordination. Mitigation: idempotency + transfer lifecycle coordination.
- **Substitution abuse**. Mitigation: policy + elevated permission + audit.
- **Scope creep into wave/zone picking**. Mitigation: explicit out-of-scope, single-order only.

## 19. Step-by-step implementation plan
1. Issue order aggregate + types + endpoints.
2. Allocation with removal-strategy selector (FIFO/FEFO), excluding expired/quarantined/blocked.
3. Pick tasks: full/partial/short + backorder generation.
4. Substitute item (policy + permission + audit).
5. Packing into packages + validation.
6. Staging move; dispatch document + dispatch posting (idempotent issue).
7. Serial-completeness gate + expiry/quarantine block.
8. Proof of delivery capture; reversal.
9. Transfer-shipment coordination with PHASE-06.
10. Permissions/scoping/OpenAPI; tests; docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Orders allocate via FIFO/FEFO correctly, never selecting expired/quarantined stock.
- Partial/short pick + backorders work; fill rate and pick accuracy metrics available.
- Serial completeness and expiry/quarantine blocks enforced.
- Dispatch issues stock idempotently; reversal re-credits; PoD captured.
- Substitution gated and audited.

## 21. Quality Gate
- [ ] FIFO/FEFO removal strategies correct and separate from valuation.
- [ ] Expired/quarantined/blocked stock never shipped; serial completeness enforced.
- [ ] Partial/short pick + backorders + substitution (gated) correct.
- [ ] Dispatch idempotent; reversal preserves trace; balances correct.
- [ ] Warehouse/org scoping; wave/cluster/zone picking confirmed out-of-scope.
- [ ] Build clean; suite green; OpenAPI in sync.

## 22. Definition of Done
Outbound orders can be allocated (FIFO/FEFO), picked (full/partial/short with backorders), substituted (by policy), packed, staged, dispatched (idempotent issue with documents and PoD), and reversed — with expired/quarantined stock blocked and serial completeness enforced, fully scoped/audited/tested. Ready for PHASE-08.

## 23. Rollback/recovery considerations
Reverse dispatch to re-credit stock (append-only). Cancel unallocated/unpicked orders freely. Backorders re-releasable. Phase rollback pre-adoption = revert module + migration.

## 24. Final checklist
- [ ] Issue orders (all types) + allocation with FIFO/FEFO.
- [ ] Picking (full/partial/short) + backorders + substitution (gated).
- [ ] Packing + staging + dispatch + documents + PoD + reversal.
- [ ] Expiry/quarantine block + serial completeness.
- [ ] Idempotency/scoping; wave/zone picking excluded; tests green; docs/ADR/CHANGELOG/brain updated.
