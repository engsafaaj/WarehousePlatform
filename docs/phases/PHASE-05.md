# PHASE-05 — Inbound & Putaway

> **STATUS: COMPLETE (with Docker caveats) — 2026-07-16.** Build clean (0 warnings); 88 tests pass, 3 Docker-gated skips. Inbound module (ExpectedReceipt/GoodsReceipt/PutawayTask) + `InboundService` posts every stock change through `MovementEngine` — atomic + idempotent. Full/partial/blind receiving, per-line tolerance + override permission, lot/serial/expiry capture, inspection→Quarantined routing, labels, rule-based putaway suggest+complete, reversal. Tracking-flag lock enforced. Quality Gate PASSED. See [.agent/CURRENT_PHASE.md](../../.agent/CURRENT_PHASE.md), [ADR-0009](../decisions/ADR-0009-inbound-putaway.md). Deviations: `InboundService` in Persistence; ASN deferred; putaway suggestion is a simple pluggable rule.

## 1. Phase name
Inbound & Putaway.

## 2. Goal
Implement the receiving side of the warehouse: expected receipts (and optional ASN), receiving with full/partial quantities and tolerances, blind receiving, lot/serial/expiry capture, label printing hooks, quality routing to inspection/quarantine, putaway task generation with rule-based location suggestions, and idempotent posting/reversal — all posting to the PHASE-04 ledger.

## 3. Why it comes in this order
Inbound is the first real business flow and the primary way stock enters the ledger. It exercises the movement engine (receipts, quarantine routing, putaway moves) end to end and must exist before internal ops and outbound have anything to move or ship.

## 4. Prerequisites
PHASE-04 movement engine, lots/serials, statuses, idempotency, reversal. PHASE-03 items (tracking flags, expiry), locations (dock/quarantine/storage), reason codes. PHASE-02 permissions/scoping.

## 5. In-scope
- `ExpectedReceipt` (a.k.a. inbound order / PO receipt expectation) with lines (item, expected qty, UOM).
- Optional `ASN` (advance ship notice) linking to an expected receipt.
- Receiving: full and partial receipts against expected lines; over/under tolerance rules; **blind receiving** (no expected doc).
- Capture of lot number, serial numbers, expiry/manufacture dates at receipt per item tracking flags.
- Label printing hook (generate label payload / event; actual hardware later).
- Quality routing: mark received stock for inspection ⇒ post into Quarantined status (routes to PHASE-08 quality) or directly Available.
- Putaway: generate putaway tasks moving stock from dock/receiving to storage; rule-based location suggestions (item's default zone, capacity, same-lot consolidation).
- Posting (append receipt movements to ledger) and reversal; idempotent posting.

## 6. Out-of-scope
- Actual quality inspection/disposition logic (PHASE-08) — inbound only *routes* to quarantine.
- Purchase order management / supplier master / procurement (Integrations/backlog).
- Cross-docking, advanced slotting optimization (backlog).
- Physical label hardware/printers (only the payload/event here).

## 7. Affected modules
Inbound (created). Posts to Inventory (movement engine). Consumes Catalog, Warehouses, Quality (quarantine routing handoff via Contracts), IdentityAccess, Audit.

## 8. Expected files/projects
- `Modules/Inbound/{Domain,Application,Infrastructure,Contracts}` — `ExpectedReceipt`, `ReceiptLine`, `Asn`, `GoodsReceipt`, `PutawayTask`, tolerance rules, location-suggestion service, posting/reversal handlers.
- Location-suggestion strategy in Inbound.Application (rule-based, pluggable).

## 9. Domain rules
- Received quantity per line must respect tolerance: `expected * (1 - underTol) <= received <= expected * (1 + overTol)`; outside tolerance requires override permission + reason, or is rejected per policy.
- Blind receipt has no expected doc; still requires item, location, tracking data, reason.
- Lot/serial/expiry capture is mandatory when the item's tracking flags require it (enforced by ledger in PHASE-04).
- Received-to-inspection stock posts as Quarantined and is not Available until quality releases it (PHASE-08).
- A `GoodsReceipt` is posted atomically (all lines) and is idempotent; once posted it can only be corrected by reversal.
- Putaway moves stock from the receiving/dock location to a storage location; task completion posts a move movement; suggestions never auto-execute without confirmation.
- Partial receipts leave the expected line open for the remaining quantity; closing a line is explicit.

## 10. Expected API endpoints
- Expected receipts: `GET/POST /api/v1/inbound/expected-receipts`, `GET/PATCH /api/v1/inbound/expected-receipts/{id}`, `POST .../{id}/close`.
- ASN: `POST /api/v1/inbound/asns`, `GET /api/v1/inbound/asns/{id}`.
- Receiving: `POST /api/v1/inbound/receipts` (against expected or blind; Idempotency-Key), `GET /api/v1/inbound/receipts/{id}`, `POST /api/v1/inbound/receipts/{id}/post`, `POST /api/v1/inbound/receipts/{id}/reverse`.
- Labels: `POST /api/v1/inbound/receipts/{id}/labels` (generate label payloads).
- Putaway: `GET /api/v1/inbound/putaway-tasks`, `POST /api/v1/inbound/putaway-tasks/{id}/suggest-location`, `POST /api/v1/inbound/putaway-tasks/{id}/complete` (Idempotency-Key).

## 11. Database changes
Tables (tenant + warehouse scoped, row-versioned): `expected_receipts`, `expected_receipt_lines`, `asns`, `asn_lines`, `goods_receipts`, `goods_receipt_lines` (with lot/serial/expiry captured, qty `numeric(18,4)`), `putaway_tasks`. Tolerance config on item/category or receipt. Indexes by expected-receipt status, supplier ref, item. Goods receipt links to ledger transactions via `document_type='GoodsReceipt', document_id`.

## 12. Security requirements
Permissions: `inbound.expectedreceipt.write`, `inbound.receive`, `inbound.receive.tolerance.override`, `inbound.post`, `inbound.reverse`, `inbound.putaway.execute`. Warehouse-scoped: receive only at assigned warehouses/docks. Tolerance override is a distinct elevated permission and audited. Org/warehouse scoping on all reads/writes. Idempotency on post/complete.

## 13. Logging & observability
Audit receipts, tolerance overrides, quarantine routing, reversals, putaway completion. OTel spans linking receipt → ledger postings via correlation id. Metrics: receipts posted, lines over/under tolerance, blind receipts, dock-to-stock time (receipt posted → putaway complete), quarantine-routed quantity.

## 14. Test cases
- Full receipt against expected line posts correct ledger movement; balance increments; line closed.
- Partial receipt leaves remainder open; subsequent receipt completes it.
- Over-tolerance without override ⇒ rejected; with override permission + reason ⇒ accepted + audited.
- Blind receipt (no expected doc) posts correctly with reason.
- Lot/serial/expiry capture: lot-tracked item without lot ⇒ rejected; serial received twice ⇒ rejected (via ledger).
- Receive-to-inspection posts Quarantined; stock not Available.
- Idempotent post: posting the same receipt twice with same key ⇒ one set of ledger entries.
- Reverse a posted receipt ⇒ compensating movements; balances restored; originals immutable.
- Putaway: suggestion respects item default zone/capacity; completion moves stock dock→storage; balances follow.
- Tenant/warehouse isolation: cannot receive into another org/warehouse.

## 15. Performance considerations
Multi-line receipts post in one atomic batch to the ledger. Location-suggestion queries indexed by warehouse/zone/capacity. Label generation async where volume is high. Putaway task lists paginated. Dock-to-stock metric computed from timestamps, not scans.

## 16. Migration considerations
New tables reference existing catalog/location/ledger; no change to ledger schema. Tolerance defaults seeded. Applies from empty DB. Quarantine routing writes ledger entries consumed by PHASE-08 — keep the `document_type`/status contract stable.

## 17. Documentation updates
OpenAPI for inbound endpoints. `docs/GLOSSARY.md` (expected receipt, ASN, blind receiving, tolerance, putaway). ADR: tolerance policy, blind receiving, putaway suggestion strategy. `CHANGELOG.md`, brain files.

## 18. Risks
- **Receiving bypasses ledger invariants**. Mitigation: all stock changes go through the movement engine, never direct balance writes.
- **Tolerance abuse**. Mitigation: elevated override permission + audit.
- **Quarantine stock treated as available**. Mitigation: post as Quarantined status; outbound blocks it (PHASE-07).
- **Duplicate posting** on retries. Mitigation: idempotency keys.

## 19. Step-by-step implementation plan
1. Expected receipt + lines aggregate + endpoints.
2. Optional ASN linking.
3. Goods receipt aggregate: full/partial/blind, tolerance rules, lot/serial/expiry capture.
4. Posting handler → movement engine (atomic multi-line, idempotent); quarantine routing via status.
5. Reversal handler.
6. Label payload generation hook/event.
7. Putaway task generation + rule-based location suggestion + completion (move movement).
8. Permissions + warehouse scope; OpenAPI.
9. Tests (section 14) under Testcontainers.
10. Docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Receipts (full/partial/blind) post correct ledger movements; balances match.
- Tolerance and override behavior correct and audited.
- Quarantine routing produces non-available stock.
- Idempotent posting + reversal proven.
- Putaway moves stock with rule-based suggestions; dock-to-stock metric available.

## 21. Quality Gate
- [ ] All receipts post through the movement engine (no direct balance writes).
- [ ] Tolerance, blind receiving, lot/serial/expiry capture correct and tested.
- [ ] Idempotent posting + reversal verified.
- [ ] Quarantine routing yields non-available stock.
- [ ] Putaway suggestions + completion move stock correctly.
- [ ] Warehouse/org scoping enforced; build clean; suite green; OpenAPI in sync.

## 22. Definition of Done
Stock can be received (expected, partial, blind) with proper tolerances, tracking capture, quarantine routing, labels, and rule-based putaway, all posted idempotently and reversibly to the ledger, permission- and warehouse-scoped, and tested. Ready for PHASE-06.

## 23. Rollback/recovery considerations
Correct mistaken receipts via reversal (append-only), never edits. Reopen an incorrectly closed line by policy. Phase rollback pre-adoption = revert module + migration; ledger integrity guaranteed by PHASE-04.

## 24. Final checklist
- [ ] Expected receipts / ASN / blind receiving implemented.
- [ ] Tolerances + override + lot/serial/expiry capture.
- [ ] Idempotent posting + reversal via movement engine.
- [ ] Quarantine routing + label hook.
- [ ] Putaway tasks + rule-based suggestions + completion.
- [ ] Tests green; scoping enforced; docs/ADR/CHANGELOG/brain updated.
