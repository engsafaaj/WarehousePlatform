# Scope Matrix — WarehousePlatform

> Baseline v1.0 — 2026-07-16. Maps every capability domain to a tier and to a phase. Traces to `REQUIREMENTS.md`.
> **Tiers:** Core (ships first, mandatory) / Standard (v1, common needs) / Advanced (optional module) / Future (backlog) / Out-of-scope (not this product).

---

## 1. Tier → Meaning → Phase Window

| Tier | Meaning | Typical phase window | Mandatory for a simple warehouse? |
|------|---------|----------------------|-----------------------------------|
| Core | The invariant spine: topology, catalog, ledger, balance, basic in/out, security. Without it there is no product. | PHASE-00…07 | Yes |
| Standard | Expected in a real single-org deployment: packing/shipping, returns, counting, quality, replenishment, reporting, workflow, WA valuation. | PHASE-08…12 | Mostly |
| Advanced | Optional opt-in modules for larger operations: wave/cluster/zone picking, batch picking, slotting, directed putaway refinements. | PHASE-13+ | No |
| Future | Backlog, post-v1: labor mgmt, route optimization, forecasting, FIFO/LIFO/standard valuation, external channels, SaaS commercial edition. | Post-v1 | No |
| Out-of-scope | Not part of this product's purpose: RFID, voice, robotics/AS-RS, yard mgmt, full accounting/purchasing/sales. | — | No |

## 2. Capability Domain → Tier → Phase → Rationale (with REQ refs)

| Domain | Tier | Phase | REQ refs | One-line rationale |
|--------|:----:|:-----:|----------|--------------------|
| Organizations & legal entities | Core | 02 | REQ-ORG-001..007 | Everything is scoped by org; needed from day one |
| Business partners (supplier/customer/carrier) | Standard | 05 | REQ-ORG-008 | Reference data for inbound/outbound, not the spine |
| Warehouse topology (site→bin) | Core | 02 | REQ-WHS-001..010 | Stock must live somewhere addressable |
| Special/virtual locations | Core | 02/04 | REQ-WHS-004,010 | Ledger balance needs transit/adjustment sinks |
| Location capacity constraints | Standard | 02 | REQ-WHS-005 | Useful, not required for correctness |
| Items/variants/barcodes | Core | 03 | REQ-ITM-001..008 | No inventory without an item master |
| Item images/documents | Future | 12 | REQ-ITM-010 | Nice-to-have metadata |
| UOM + conversions + packaging | Core | 03 | REQ-UOM-001..008 | Base-qty normalization underpins the ledger |
| Handling unit / license plate | Standard | 05 | REQ-UOM-006, REQ-DIM-007 | Improves handling; simple warehouses can skip |
| Stock dimensions (lot/serial/status/owner/expiry/LP) | Core | 04 | REQ-DIM-001..009 | Identity of a stock quantity |
| Immutable inventory ledger | Core | 04 | REQ-LDG-001..012 | The heart of the product |
| Stock balance projection + reconcile | Core | 04 | REQ-BAL-001..008 | Trust = rebuildable balance |
| Inbound / receiving | Core | 05 | REQ-INB-001..010 | Stock has to get in |
| Putaway (basic) | Core | 05 | REQ-PUT-001,003,006,007 | Move received stock to storage |
| Directed putaway strategies | Advanced | 13 | REQ-PUT-002,004,005 | Optimization, opt-in |
| Internal transfers/moves/adjustments | Core | 06 | REQ-INT-001..009 | Day-to-day stock reality |
| Removal strategies FIFO/FEFO | Core | 06 | REQ-RMV-001,002,004,005 | Correct consumption order |
| Removal LIFO / manual override | Standard | 06/07 | REQ-RMV-003,006 | Less common, still expected |
| Removal fixed-bin/nearest refinements | Advanced | 13 | REQ-RMV-007 | Optimization, opt-in |
| Outbound / issue + reservation/allocation | Core | 07 | REQ-OUT-001..009 | Stock has to get out, correctly |
| Basic pick tasks | Core | 07 | REQ-PIK-001..003 | Operators need a to-do |
| Batch/wave/cluster/zone picking | Advanced | 13 | REQ-PIK-004,005,006 | Throughput optimization, opt-in module |
| Route/path optimization | Future | 13 | REQ-PIK-007 | Backlog optimization |
| Voice/RFID-directed picking | Out-of-scope | — | REQ-PIK-008, REQ-ING-005 | Not this product in v1 |
| Packing & shipping | Standard | 08 | REQ-SHP-001..005,007 | Expected for real fulfillment |
| Carrier/label/rate integration | Future | — | REQ-SHP-006 | External integration backlog |
| Returns (customer + vendor) | Standard | 09 | REQ-RET-001..006 | Real operations need it |
| Cycle & full counting | Standard | 10 | REQ-CNT-001..008 | Accuracy discipline |
| Traceability + recall | Standard | 10 | REQ-TRC-001..006 | Regulated goods need it; cheap given the ledger |
| Quality / quarantine / disposition | Standard | 09 | REQ-QLT-001..007 | Controlled goods |
| Replenishment (reorder point/safety stock/min-max) | Standard | 11 | REQ-RPL-001..006 | Keeps stock available |
| Demand forecasting / auto-PO | Future | — | REQ-RPL-007 | Planning backlog |
| Valuation — Weighted Average | Standard | 11 | REQ-VAL-001..005,007 | Single method in v1 |
| Valuation — FIFO/LIFO/Standard | Future | — | REQ-VAL-006 | Method expansion backlog |
| Approvals / workflow states | Standard | 12 | REQ-WFL-001..007 | Governance on documents |
| Notifications (in-app, low-stock, expiry) | Standard | 12 | REQ-NOT-001..004,006 | Operational awareness |
| Notifications external channels (email/SMS/push) | Future | — | REQ-NOT-005 | Channel integration backlog |
| Reporting / KPIs | Standard | 12 | REQ-RPT-001..009 | Visibility |
| Integrations boundary + master-data import | Standard | 12 | REQ-ING-001,002 | Clean seam for externals |
| Webhooks / ERP / e-commerce connectors | Future | 12/— | REQ-ING-003,004 | Ecosystem backlog |
| Versioned API + Problem Details + idempotency + concurrency | Core | 00/04 | REQ-API-001..010 | Platform contract |
| Security (OIDC/JWT, RBAC, org scoping, OWASP) | Core | 01/13 | REQ-SEC-001..012 | Non-negotiable |
| Audit log | Core | 12 | REQ-AUD-001..004 | Accountability |
| Observability / backup / migrations / perf | Core | 00/13 | REQ-NFR-001..018 | Operability |
| Central naming | Core | 00 | REQ-NFR-016 | Rebrandable from one place |
| Multi-tenant SaaS commercial edition (billing, self-serve) | Future | — | — | Seams exist; product edition is backlog |

## 3. Explicitly OUT of Scope for v1 (and where they go)

| Capability | Status | Where it lands | Why out for v1 |
|------------|--------|----------------|----------------|
| RFID | Out-of-scope | Not planned as core product | Hardware middleware; no dependency in the domain |
| Voice picking | Out-of-scope | Not planned | Hardware/UX layer; picking works without it |
| Wave/cluster picking algorithms | Advanced (deferred) | PHASE-13+ optional module | Optimization; basic picking suffices for v1 |
| Zone-optimized picking | Advanced (deferred) | PHASE-13+ optional module | Same |
| Route / travel-path optimization | Future | Post-v1 backlog | Requires layout modeling not in v1 |
| Slotting optimization | Advanced (deferred) | PHASE-13+ optional module | Analytical add-on |
| Labor management | Future | Post-v1 backlog | Workforce module beyond stock truth |
| Robotics / AS-RS integration | Out-of-scope | Not planned | External automation systems |
| Yard / dock scheduling management | Out-of-scope | Not planned | Adjacent domain |
| Full accounting / GL | Out-of-scope | Integrate to an ERP instead | We value stock (WA), not run the books |
| Purchasing / procurement | Out-of-scope | Integrate/import expected receipts | We receive, we don't buy |
| Sales / CRM | Out-of-scope | Integrate/import issue orders | We issue, we don't sell |
| Valuation beyond WA (FIFO/LIFO/standard) | Future | Post-v1 backlog | Method expansion after WA proven |
| External notification channels | Future | Integrations, post-v1 | In-app first |
| Carrier labels / rate shopping | Future | Integrations, post-v1 | Reports first |
| Demand forecasting / auto-PO | Future | Replenishment, post-v1 | Rules first |
| Commercial multi-company SaaS edition | Future | Post-v1 productization | Multi-tenant seams already present |

## 4. Tier → Phase Rollup

| Phase | Tier focus | Domains landing |
|-------|-----------|-----------------|
| PHASE-00 | Core | API/platform, central naming, CPM, migrations, observability |
| PHASE-01 | Core | Security (OIDC/JWT, RBAC, org scoping) |
| PHASE-02 | Core | Organizations, warehouse topology |
| PHASE-03 | Core | Catalog, UOM, packaging |
| PHASE-04 | Core | Stock dimensions, ledger, balance, reconcile |
| PHASE-05 | Core | Inbound, putaway |
| PHASE-06 | Core | Internal ops, removal strategies FIFO/FEFO |
| PHASE-07 | Core | Outbound, reservation/allocation, basic picking |
| PHASE-08 | Standard | Packing, shipping |
| PHASE-09 | Standard | Returns, quality/quarantine |
| PHASE-10 | Standard | Counting, traceability, recall |
| PHASE-11 | Standard | Replenishment, WA valuation |
| PHASE-12 | Standard | Approvals/workflow, notifications, reporting, audit, integrations boundary |
| PHASE-13 | Core+ | Hardening: perf, OWASP, backup/restore, SaaS-readiness; Advanced modules begin (wave/cluster/slotting/directed putaway) |

## 5. Guardrail

No Advanced/Future capability is ever a prerequisite for a Core/Standard flow. A single warehouse with one zone must run end-to-end (receive → putaway → issue → ship → count) using only Core/Standard capabilities, with near-zero configuration.
