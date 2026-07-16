# PHASE-08 — Returns, Quality & Traceability

## 1. Phase name
Returns, Quality & Traceability.

## 2. Goal
Implement returns (customer/internal/supplier) with optional RMA and reasons, quality inspection and disposition (restock/repair/quarantine/return-to-supplier/scrap), quality orders with sampling plans and acceptance criteria, quarantine/release/rework, and full traceability: backward trace, forward trace, recall simulation, and expiry controls — all with reversal entries that preserve the trace chain.

## 3. Why it comes in this order
Returns and quality close the loop after outbound (07) and inbound quarantine routing (05). Traceability depends on a complete ledger with lots/serials (04) and all the movement-producing flows (05–07) existing, so backward/forward trace and recall simulation have real data to walk.

## 4. Prerequisites
PHASE-04 (ledger, lots, serials, statuses, reversal), PHASE-05 (quarantine routing), PHASE-07 (shipments to return against). PHASE-02 permissions/scoping.

## 5. In-scope
- **Returns**: customer returns (against a dispatch), internal returns, supplier returns (return-to-supplier); return reasons; optional **RMA**.
- **Inspection** of returned/received stock; **disposition**: restock (to Available), repair/rework, quarantine, return-to-supplier, scrap.
- **Quality orders**: triggered on receipt/return; **sampling plans**, **acceptance criteria**; accept/reject.
- **Quarantine / release / rework** status transitions.
- **Traceability**: backward trace (where did this lot/serial come from), forward trace (where did it go), **recall simulation** (impact of a bad lot across customers/shipments), expiry controls (near-expiry, expired quarantine).
- **Reversal entries preserving the trace chain**.

## 6. Out-of-scope
- Supplier/customer master and RMA portals (Integrations/backlog).
- Lab/instrument integration, statistical SPC dashboards (backlog).
- Warranty/service management.

## 7. Affected modules
Returns, Quality (created). Posts to Inventory. Consumes Outbound (dispatch link), Inbound (quarantine), Catalog, Warehouses, IdentityAccess, Audit.

## 8. Expected files/projects
- `Modules/Returns/{Domain,Application,Infrastructure,Contracts}` — `ReturnOrder` (customer/internal/supplier), `Rma`, `ReturnLine`, disposition handlers, posting/reversal.
- `Modules/Quality/{Domain,Application,Infrastructure,Contracts}` — `QualityOrder`, `SamplingPlan`, `AcceptanceCriteria`, `Inspection`, quarantine/release/rework transitions, trace services (backward/forward/recall).

## 9. Domain rules
- A **customer return** references a dispatch/serial/lot; returned stock enters as Quarantined (or a returns location) pending inspection; disposition decides final status.
- **Disposition** posts the appropriate movement: restock → Available; quarantine → Quarantined; scrap → out; return-to-supplier → out (to supplier); repair/rework → rework status, then back to inspection.
- **Quality order** with a sampling plan defines sample size and acceptance number; inspection result (accept/reject) drives disposition; rejected lots quarantined.
- **Traceability**: backward trace walks ledger `document`/lot/serial links from current stock back to receipt/supplier; forward trace walks from a lot/serial to every dispatch/customer; **recall simulation** takes a lot/serial and lists all downstream shipments and remaining on-hand without changing state.
- **Expiry controls**: near-expiry and expired stock flagged; expired stock auto-eligible for quarantine/scrap workflows; blocked from outbound (enforced in 07).
- **Reversal** of a return/disposition appends compensating movements and **must preserve the trace chain** (never orphan a lot/serial history).

## 10. Expected API endpoints
- Returns: `GET/POST /api/v1/returns` (type: customer/internal/supplier), `GET /api/v1/returns/{id}`, `POST .../{id}/receive`, `POST .../{id}/disposition` (Idempotency-Key), `POST .../{id}/reverse`.
- RMA: `POST /api/v1/returns/rmas`, `GET /api/v1/returns/rmas/{id}`.
- Quality orders: `GET/POST /api/v1/quality/orders`, `POST .../{id}/sample`, `POST .../{id}/inspect`, `POST .../{id}/accept`, `POST .../{id}/reject`.
- Quarantine/rework: `POST /api/v1/quality/quarantine/{stockRef}/release`, `POST /api/v1/quality/rework`, `POST /api/v1/quality/rework/{id}/complete`.
- Sampling plans / criteria: `GET/POST /api/v1/quality/sampling-plans`, `GET/POST /api/v1/quality/acceptance-criteria`.
- Traceability: `GET /api/v1/quality/trace/backward?lot=|serial=`, `GET /api/v1/quality/trace/forward?lot=|serial=`, `POST /api/v1/quality/recall-simulations` (lot/serial ⇒ impact report), `GET /api/v1/quality/expiry?window=` (near-expiry/expired).

## 11. Database changes
Tables: `return_orders`, `return_lines`, `rmas`, `quality_orders`, `sampling_plans`, `acceptance_criteria`, `inspections`, `inspection_results`, `dispositions`, `rework_orders`, `recall_simulations`. Trace is computed over the immutable ledger (lot/serial/document links) — no denormalized trace table required (optionally a read-model for performance). Links to ledger via `document_type`/`document_id`. Indexes on lot/serial for trace queries.

## 12. Security requirements
Permissions: `returns.create/receive/disposition/reverse`, `quality.order.manage`, `quality.inspect`, `quality.disposition`, `quality.release`, `quality.recall.simulate`, `quality.trace.read`. Disposition and quarantine release are elevated + audited. Recall simulation read-only. Org/warehouse scoping on all. Idempotency on disposition/return receive.

## 13. Logging & observability
Audit returns, dispositions, quarantine releases, rejections, rework. OTel spans across return→inspect→disposition. Metrics: return rate by reason, quarantine dwell time, disposition mix, rejection rate, near-expiry count, recall simulation runs. Trace queries logged (who traced what) for compliance.

## 14. Test cases
- Customer return against a dispatch enters Quarantined; disposition=restock ⇒ Available; disposition=scrap ⇒ out; return-to-supplier ⇒ out to supplier.
- Quality order with sampling plan: accept ⇒ stock released to Available; reject ⇒ lot quarantined.
- Rework: quarantined stock → rework → back to inspection → disposition.
- **Backward trace** of a lot returns its receipt/supplier origin; **forward trace** of a lot returns all dispatches/customers it reached.
- **Recall simulation** for a bad lot lists all downstream shipments + remaining on-hand, changes nothing.
- Expiry controls: near-expiry window lists correct items; expired stock flagged and blocked from outbound.
- Reversal of a disposition/return preserves the trace chain (lot/serial history intact, no orphans).
- Serial-tracked return: serial re-enters correct state; cannot restock a serial that was never shipped.
- Tenant/warehouse isolation on returns, quality, and trace.

## 15. Performance considerations
Trace queries can be deep — index lot/serial and document links; consider a materialized trace read-model for large histories (record the ceiling; build only if needed). Recall simulation is read-only set-based over the ledger. Expiry queries indexed on lot expiry date. Inspection lists paginated.

## 16. Migration considerations
New tables reference ledger/catalog; trace computed over existing immutable ledger — no ledger change. Optional trace read-model rebuildable from ledger (consistent with PHASE-04 rebuild philosophy). Applies from empty DB.

## 17. Documentation updates
OpenAPI for returns/quality/trace endpoints. ADR: disposition model, sampling/acceptance model, traceability approach (ledger-derived vs read-model), recall simulation. `docs/GLOSSARY.md` (RMA, disposition, sampling plan, backward/forward trace, recall). `CHANGELOG.md`, brain files.

## 18. Risks
- **Broken trace chain** on reversal/correction. Mitigation: append-only reversal referencing originals; test that trace stays intact.
- **Restocking bad stock**. Mitigation: disposition gated by inspection result + permission.
- **Recall gaps** (missing links). Mitigation: enforce lot/serial + document links on all movements from PHASE-04 onward; recall simulation test.
- **Expiry not enforced**. Mitigation: expiry controls + outbound block (07).

## 19. Step-by-step implementation plan
1. Return orders (customer/internal/supplier) + optional RMA + receive.
2. Disposition handlers (restock/quarantine/scrap/return-to-supplier/rework) posting movements.
3. Quality orders + sampling plans + acceptance criteria + inspection accept/reject.
4. Quarantine release + rework lifecycle.
5. Traceability: backward + forward trace over the ledger.
6. Recall simulation (read-only impact report).
7. Expiry controls (near-expiry/expired queries + flags).
8. Reversal preserving trace chain.
9. Permissions/scoping/OpenAPI; tests; docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Returns + dispositions post correct movements; balances/statuses correct.
- Quality orders with sampling/acceptance drive release/quarantine.
- Backward/forward trace and recall simulation return correct, complete results.
- Expiry controls surface near-expiry/expired stock; outbound block confirmed.
- Reversal preserves trace chain.

## 21. Quality Gate
- [ ] Returns + all dispositions post correct ledger movements.
- [ ] Quality orders + sampling + acceptance criteria correct.
- [ ] Backward trace, forward trace, and recall simulation correct and complete.
- [ ] Expiry controls enforced; reversal preserves trace chain (no orphans).
- [ ] Warehouse/org scoping; build clean; suite green; OpenAPI in sync.

## 22. Definition of Done
Returns of all types are received, inspected, and dispositioned; quality orders with sampling/acceptance gate stock release; quarantine/rework lifecycles work; full backward/forward traceability and recall simulation operate over the immutable ledger; expiry controls are enforced; reversals preserve the trace chain — all scoped/audited/tested. Ready for PHASE-09.

## 23. Rollback/recovery considerations
All corrections append-only via reversal, preserving trace. Trace read-model (if built) rebuildable from ledger. Recall simulation never mutates state. Phase rollback pre-adoption = revert modules + migration.

## 24. Final checklist
- [ ] Returns (customer/internal/supplier) + RMA + dispositions.
- [ ] Quality orders + sampling + acceptance + quarantine/rework.
- [ ] Backward/forward trace + recall simulation + expiry controls.
- [ ] Reversal preserves trace chain; scoping/audit enforced.
- [ ] Tests green; docs/ADR/CHANGELOG/brain updated.
