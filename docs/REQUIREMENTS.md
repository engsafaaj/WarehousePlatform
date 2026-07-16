# Requirements Catalog — WarehousePlatform

> Baseline v1.0 — 2026-07-16. Master requirements list. Other docs trace to these IDs.
> **ID scheme:** `REQ-<AREA>-NNN`. **Tier:** Core / Standard / Advanced / Future. **Owner:** owning module. **Phase:** PHASE-00…13.
> Tiers defined in `SCOPE_MATRIX.md`; terms in `DOMAIN_GLOSSARY_AR_EN.md`; model in `DOMAIN_MODEL.md`.

Legend for tiers: **C**=Core, **S**=Standard, **A**=Advanced, **F**=Future.

---

## 1. Organizations & Entities (`REQ-ORG`) — Owner: Organizations

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-ORG-001 | The system stores one or more Organizations; every business record carries an `OrganizationId`. | C | Organizations | 02 |
| REQ-ORG-002 | An Organization has one or more Legal Entities (name, tax id, address, currency). | C | Organizations | 02 |
| REQ-ORG-003 | All data access is scoped by `OrganizationId`; cross-org access is denied by default. | C | Organizations | 01 |
| REQ-ORG-004 | Organization has configurable display name, locale default (AR/EN), and time zone (storage stays UTC). | C | Organizations | 02 |
| REQ-ORG-005 | Legal Entity may own stock (owner dimension) distinct from the operating Organization. | S | Organizations | 04 |
| REQ-ORG-006 | Org/Entity records are soft-managed (active/inactive), never hard-deleted when referenced. | C | Organizations | 02 |
| REQ-ORG-007 | Multi-tenant boundaries between Organizations are explicit and covered by isolation tests. | C | Organizations | 01 |
| REQ-ORG-008 | Partner/Business Partner records (supplier, customer, carrier) exist as reference master data. | S | Organizations | 05 |

## 2. Warehouse Topology (`REQ-WHS`) — Owner: Warehouses

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-WHS-001 | An Organization has Sites; a Site has one or more Warehouses. | C | Warehouses | 02 |
| REQ-WHS-002 | A Warehouse contains Zones; Zones contain Aisles; Aisles contain Racks; Racks contain Levels; Levels contain Bins/Locations. | C | Warehouses | 02 |
| REQ-WHS-003 | Every Location has a unique code within its Warehouse and a type (storage, dock, staging, quarantine, receiving, shipping, virtual). | C | Warehouses | 02 |
| REQ-WHS-004 | Special locations exist: Dock, Staging, Quarantine, Receiving, Shipping, Loss/Adjustment (virtual). | C | Warehouses | 02 |
| REQ-WHS-005 | Locations have optional capacity attributes (max weight, max volume, max units) recorded for future constraints. | S | Warehouses | 02 |
| REQ-WHS-006 | Locations can be marked pickable / putawayable / countable independently. | S | Warehouses | 06 |
| REQ-WHS-007 | Topology supports zones as functional groupings (fast/slow moving, temperature) as attributes. | S | Warehouses | 02 |
| REQ-WHS-008 | A Location can be blocked (no movements in/out) with a reason, reversible. | C | Warehouses | 06 |
| REQ-WHS-009 | Topology nodes are immutable in identity (code) once stock has moved through them; renaming keeps history. | C | Warehouses | 02 |
| REQ-WHS-010 | Virtual locations model in-transit, in-inspection, and adjustment sinks/sources for ledger balance. | C | Warehouses | 04 |

## 3. Item Master Data (`REQ-ITM`) — Owner: Catalog

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-ITM-001 | The system stores Items (SKU, name AR/EN, description, category, status). | C | Catalog | 03 |
| REQ-ITM-002 | An Item may have Variants (e.g., size/color) each with its own SKU/barcode. | C | Catalog | 03 |
| REQ-ITM-003 | Items/Variants carry one or more Barcodes (EAN/UPC/Code128/QR), each unique within the org. | C | Catalog | 03 |
| REQ-ITM-004 | An Item declares a base UOM; all quantities normalize to base qty in the ledger. | C | Catalog | 03 |
| REQ-ITM-005 | Item flags: lot-tracked, serial-tracked, expiry-tracked, quality-controlled — mutually consistent. | C | Catalog | 03 |
| REQ-ITM-006 | Item has category/classification and optional ABC class attribute. | S | Catalog | 03 |
| REQ-ITM-007 | Item can define shelf-life / min-remaining-shelf-life for FEFO and receiving rejection. | S | Catalog | 03 |
| REQ-ITM-008 | Item can be active/inactive; inactive items block new movements but keep history/balance. | C | Catalog | 03 |
| REQ-ITM-009 | Item attributes support weight/volume per base UOM for capacity/packing use. | S | Catalog | 03 |
| REQ-ITM-010 | Item images/documents may be attached (reference only, stored outside domain rules). | F | Catalog | 12 |
| REQ-ITM-011 | Item-warehouse settings (default location, storage class) can override org defaults. | S | Catalog | 06 |

## 4. UOM & Packaging (`REQ-UOM`) — Owner: Catalog

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-UOM-001 | The system defines Units of Measure with code and name AR/EN. | C | Catalog | 03 |
| REQ-UOM-002 | UOM Conversions define factor between a UOM and the item base UOM (decimal, exact). | C | Catalog | 03 |
| REQ-UOM-003 | Packaging Levels model each/inner/case/pallet with quantity per parent level. | C | Catalog | 03 |
| REQ-UOM-004 | Every stored/moved quantity persists both entered UOM+qty and computed base qty. | C | Catalog | 03 |
| REQ-UOM-005 | Conversions are exact decimal; the system forbids lossy rounding that breaks reconciliation. | C | Catalog | 03 |
| REQ-UOM-006 | A Handling Unit / License Plate can represent a packaging level holding stock as a unit. | S | Inventory | 05 |
| REQ-UOM-007 | Barcode can encode a packaging level (e.g., case barcode) resolving to base qty on scan. | S | Catalog | 03 |
| REQ-UOM-008 | UOM conversions are versioned; changing a factor does not retro-alter posted ledger base qty. | C | Catalog | 03 |

## 5. Stock Dimensions (`REQ-DIM`) — Owner: Inventory

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-DIM-001 | Stock is identified by the tuple: Org, Warehouse, Location, Item/Variant, Lot, Serial, Status, Owner, Expiry, Handling Unit. | C | Inventory | 04 |
| REQ-DIM-002 | Lot is captured when the item is lot-tracked; unique within Org+Item. | C | Inventory | 04 |
| REQ-DIM-003 | Serial is captured when serial-tracked; unique within Org+Item; quantity of a serial is exactly 1. | C | Inventory | 04 |
| REQ-DIM-004 | Stock Status enumerates: Available, Reserved, Allocated, Blocked, Quarantined, In-Transit, In-Inspection, Damaged. | C | Inventory | 04 |
| REQ-DIM-005 | Owner dimension attributes stock to a legal entity/partner (3PL scenario). | S | Inventory | 04 |
| REQ-DIM-006 | Expiry date is captured for expiry-tracked items and drives FEFO and expiry reporting. | C | Inventory | 04 |
| REQ-DIM-007 | Handling Unit (LP) groups stock and can move as a unit, preserving inner dimensions. | S | Inventory | 05 |
| REQ-DIM-008 | Status transitions are only via ledger movements, never by direct edit of a balance row. | C | Inventory | 04 |
| REQ-DIM-009 | A single physical location may hold multiple distinct stock-dimension tuples simultaneously. | C | Inventory | 04 |

## 6. Inventory Ledger (`REQ-LDG`) — Owner: Inventory

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-LDG-001 | Every stock change is recorded as an immutable, append-only `InventoryLedgerEntry`. | C | Inventory | 04 |
| REQ-LDG-002 | A ledger entry captures: movement type, reference doc, item/variant, from-location, to-location, qty, entered UOM, base qty. | C | Inventory | 04 |
| REQ-LDG-003 | A ledger entry captures lot, serial, status-before, status-after, owner, expiry, handling unit. | C | Inventory | 04 |
| REQ-LDG-004 | A ledger entry captures user, timestamp (UTC), reason code, correlation id, idempotency key, org, warehouse. | C | Inventory | 04 |
| REQ-LDG-005 | A ledger entry captures cost impact (WA) and, for reversals, a link to the entry it reverses. | S | Inventory | 11 |
| REQ-LDG-006 | Ledger entries are never updated or deleted; corrections are new reversing entries. | C | Inventory | 04 |
| REQ-LDG-007 | Movement types include: Receipt, Putaway, Move/Transfer, Reserve, Allocate, Issue, Ship, Return-In, Adjust+, Adjust-, Status-Change, Reversal. | C | Inventory | 04 |
| REQ-LDG-008 | Each movement is balanced (source decrement + destination increment) so total base qty is conserved except explicit adjustments. | C | Inventory | 04 |
| REQ-LDG-009 | The ledger enforces no-negative-available at post time by default. | C | Inventory | 04 |
| REQ-LDG-010 | Idempotency key deduplicates retried postings: one key yields one ledger effect. | C | Inventory | 04 |
| REQ-LDG-011 | Correlation id groups all ledger entries produced by one business operation/document post. | C | Inventory | 04 |
| REQ-LDG-012 | The ledger is queryable by any dimension for audit and traceability. | S | Inventory | 10 |

## 7. Stock Balance Projection (`REQ-BAL`) — Owner: Inventory

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-BAL-001 | `StockBalance` is a projection of the ledger keyed by the full stock-dimension tuple. | C | Inventory | 04 |
| REQ-BAL-002 | Balance exposes On-hand, Available, Reserved, Allocated, Blocked, Quarantined quantities. | C | Inventory | 04 |
| REQ-BAL-003 | The balance can be fully rebuilt from the ledger and must match live balance (0 variance). | C | Inventory | 04 |
| REQ-BAL-004 | A reconciliation job compares projection vs ledger sum and reports any drift. | C | Inventory | 04 |
| REQ-BAL-005 | Available = On-hand − Reserved − Allocated − Blocked − Quarantined (per dimension). | C | Inventory | 04 |
| REQ-BAL-006 | Balance updates are transactional with ledger append (same unit of work). | C | Inventory | 04 |
| REQ-BAL-007 | Balance queries are paginated and support filtering by any dimension. | C | Inventory | 04 |
| REQ-BAL-008 | Optimistic concurrency protects balance rows against lost updates. | C | Inventory | 04 |

## 8. Inbound / Receiving (`REQ-INB`) — Owner: Inbound

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-INB-001 | An Expected Receipt (ASN/PO-ref) records supplier, expected lines (item, qty, uom, lot/expiry if known). | C | Inbound | 05 |
| REQ-INB-002 | Receiving records actual received quantities per line against, over, or under expectation. | C | Inbound | 05 |
| REQ-INB-003 | Receiving captures lot, serial, expiry, quantity, and destination receiving/dock location. | C | Inbound | 05 |
| REQ-INB-004 | Posting a receipt creates ledger Receipt entries increasing on-hand at the receiving location. | C | Inbound | 05 |
| REQ-INB-005 | Over-receipt and under-receipt are flagged and require reason/approval per policy. | S | Inbound | 05 |
| REQ-INB-006 | Blind receiving (no expected receipt) is supported with mandatory item/qty capture. | S | Inbound | 05 |
| REQ-INB-007 | Received quality-controlled items land in In-Inspection/Quarantine status pending disposition. | S | Inbound/Quality | 09 |
| REQ-INB-008 | Min-remaining-shelf-life rule can reject or flag expiry-tracked receipts. | S | Inbound | 05 |
| REQ-INB-009 | A posted receipt is immutable; correction is by reversal + re-receipt. | C | Inbound | 05 |
| REQ-INB-010 | Receipt supports handling-unit/LP capture grouping received stock. | S | Inbound | 05 |

## 9. Putaway (`REQ-PUT`) — Owner: Inbound / InternalOperations

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-PUT-001 | A Putaway Task moves received stock from receiving/dock to a storage location. | C | Inbound | 05 |
| REQ-PUT-002 | Putaway destination can be suggested by simple rules (item default bin, zone) — overridable. | S | InternalOperations | 06 |
| REQ-PUT-003 | Confirming putaway posts a Move ledger entry (from receiving → storage). | C | Inbound | 05 |
| REQ-PUT-004 | Putaway respects blocked locations and capacity flags where defined. | S | InternalOperations | 06 |
| REQ-PUT-005 | Directed putaway strategies (nearest, consolidation) are Advanced/optional. | A | InternalOperations | 13 |
| REQ-PUT-006 | Putaway can move a whole handling unit/LP preserving inner dimensions. | S | InternalOperations | 06 |
| REQ-PUT-007 | Partial putaway (split across bins) is supported and each split is ledgered. | S | InternalOperations | 06 |

## 10. Internal Operations (`REQ-INT`) — Owner: InternalOperations

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-INT-001 | A Transfer Order moves stock between locations (same or different warehouse). | C | InternalOperations | 06 |
| REQ-INT-002 | Inter-warehouse transfers use an In-Transit status/virtual location until received. | C | InternalOperations | 06 |
| REQ-INT-003 | Ad-hoc Move relocates stock within a warehouse and posts a Move ledger entry. | C | InternalOperations | 06 |
| REQ-INT-004 | Status change (e.g., release from quarantine) posts a Status-Change ledger entry. | C | InternalOperations | 06 |
| REQ-INT-005 | Adjustments (+/−) correct stock with mandatory reason code and permission. | C | InternalOperations | 06 |
| REQ-INT-006 | Adjustments post to a virtual Loss/Adjustment location keeping the ledger balanced. | C | InternalOperations | 06 |
| REQ-INT-007 | Consolidation/merge and split of stock/LPs is supported and ledgered. | S | InternalOperations | 06 |
| REQ-INT-008 | Negative adjustment cannot drive available below zero except via explicit permissioned override. | C | InternalOperations | 06 |
| REQ-INT-009 | Repack/re-UOM operations recompute base qty and preserve total base quantity. | S | InternalOperations | 06 |

## 11. Removal Strategies (`REQ-RMV`) — Owner: Inventory / Outbound

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-RMV-001 | The system supports FIFO removal strategy by receipt/created date. | C | Inventory | 06 |
| REQ-RMV-002 | The system supports FEFO removal strategy by expiry date for expiry-tracked items. | C | Inventory | 06 |
| REQ-RMV-003 | LIFO removal strategy is available as an option. | S | Inventory | 06 |
| REQ-RMV-004 | Removal strategy is configurable per item/warehouse with a sane default (FEFO if expiry-tracked else FIFO). | C | Inventory | 06 |
| REQ-RMV-005 | Removal suggestions never select blocked/quarantined/expired stock. | C | Inventory | 06 |
| REQ-RMV-006 | Manual override of suggested removal is permissioned and reason-logged. | S | Inventory | 07 |
| REQ-RMV-007 | Fixed-bin / nearest-location removal refinements are Advanced/optional. | A | Inventory | 13 |

## 12. Outbound / Issue (`REQ-OUT`) — Owner: Outbound

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-OUT-001 | An Issue Order (sales/transfer/consumption) lists items, quantities, uom, destination. | C | Outbound | 07 |
| REQ-OUT-002 | Reservation soft-holds available stock against an order (Reserved status). | C | Outbound | 07 |
| REQ-OUT-003 | Allocation hard-commits specific stock (lot/serial/location) to an order (Allocated status). | C | Outbound | 07 |
| REQ-OUT-004 | Issuing posts an Issue ledger entry decreasing on-hand; available already reduced by reserve/allocate. | C | Outbound | 07 |
| REQ-OUT-005 | Over-issue beyond available is rejected; no negative stock. | C | Outbound | 07 |
| REQ-OUT-006 | Backorder handling: unfulfilled quantity is tracked when stock is short. | S | Outbound | 07 |
| REQ-OUT-007 | Cancellation of a reservation/allocation releases stock back to Available via ledger. | C | Outbound | 07 |
| REQ-OUT-008 | Partial fulfillment is supported; each partial post is ledgered and traceable. | S | Outbound | 07 |
| REQ-OUT-009 | A posted issue is immutable; correction is by reversal (or return flow). | C | Outbound | 07 |

## 13. Advanced Picking (`REQ-PIK`) — Owner: Outbound

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-PIK-001 | A basic Pick Task lists stock to pick (location, item, qty, lot/serial) per order. | C | Outbound | 07 |
| REQ-PIK-002 | Pick confirmation validates scanned location/item/lot/serial against the task. | C | Outbound | 07 |
| REQ-PIK-003 | Short-pick capture records shortfall with reason and updates the order. | S | Outbound | 07 |
| REQ-PIK-004 | Batch picking (multiple orders in one pass) is Advanced/optional. | A | Outbound | 13 |
| REQ-PIK-005 | Wave picking (grouping/release by wave) is Advanced/optional. | A | Outbound | 13 |
| REQ-PIK-006 | Cluster/zone picking is Advanced/optional. | A | Outbound | 13 |
| REQ-PIK-007 | Route/path optimization for pick travel is Future/optional. | F | Outbound | 13 |
| REQ-PIK-008 | Voice/RFID-directed picking is Out-of-scope for v1. | F | Outbound | — |

## 14. Packing & Shipping (`REQ-SHP`) — Owner: Outbound

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-SHP-001 | Packing groups picked stock into Packages (with contents and dimensions/weight optional). | S | Outbound | 08 |
| REQ-SHP-002 | A Shipment groups packages for a destination/carrier and records dispatch. | S | Outbound | 08 |
| REQ-SHP-003 | Dispatch/ship confirmation posts a Ship ledger entry removing stock from the warehouse. | S | Outbound | 08 |
| REQ-SHP-004 | Packing validates that packed quantities do not exceed picked/allocated quantities. | S | Outbound | 08 |
| REQ-SHP-005 | Shipping documents (packing list) are generated as reports (no carrier integration in v1). | S | Reporting | 08 |
| REQ-SHP-006 | Carrier/label integration and rate shopping are Future/optional. | F | Integrations | — |
| REQ-SHP-007 | A shipped shipment is immutable; correction is via return/reversal. | S | Outbound | 08 |

## 15. Returns (`REQ-RET`) — Owner: Returns

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-RET-001 | A Return records inbound-from-customer stock referencing the original issue/shipment where known. | S | Returns | 09 |
| REQ-RET-002 | Returned stock is received into a return/inspection location pending disposition. | S | Returns | 09 |
| REQ-RET-003 | Return posting creates a Return-In ledger entry; status typically In-Inspection/Quarantined. | S | Returns | 09 |
| REQ-RET-004 | Disposition of returned stock: restock (Available), scrap (Adjust−), or quarantine. | S | Returns/Quality | 09 |
| REQ-RET-005 | Return preserves original lot/serial linkage for traceability where captured. | S | Returns | 09 |
| REQ-RET-006 | Vendor returns (return to supplier) issue stock out with a return reason. | S | Returns | 09 |

## 16. Counting / Inventory (`REQ-CNT`) — Owner: InternalOperations

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-CNT-001 | Cycle Count counts a subset (location/zone/item/ABC class) without stopping operations. | S | InternalOperations | 10 |
| REQ-CNT-002 | Full/physical Count counts an entire warehouse, optionally freezing movements. | S | InternalOperations | 10 |
| REQ-CNT-003 | Count capture records counted qty per stock-dimension tuple. | S | InternalOperations | 10 |
| REQ-CNT-004 | Variance (counted − expected) is computed and shown before posting. | S | InternalOperations | 10 |
| REQ-CNT-005 | Approved variances post as Adjust+/Adjust− ledger entries with reason and user. | C | InternalOperations | 10 |
| REQ-CNT-006 | Blind count mode hides expected quantity from the counter. | S | InternalOperations | 10 |
| REQ-CNT-007 | Recount workflow before adjustment is supported for variances over threshold. | S | InternalOperations | 10 |
| REQ-CNT-008 | Counting respects and can temporarily block affected locations. | S | InternalOperations | 10 |

## 17. Traceability (`REQ-TRC`) — Owner: Inventory / Reporting

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-TRC-001 | Backward trace: for any lot/serial, resolve the receipt(s) and source it came from. | S | Inventory | 10 |
| REQ-TRC-002 | Forward trace: for any lot/serial, resolve every issue/shipment it went to. | S | Inventory | 10 |
| REQ-TRC-003 | Trace uses the immutable ledger + correlation ids as the source of truth. | C | Inventory | 10 |
| REQ-TRC-004 | Recall support: given a lot, list current on-hand locations and past outbound recipients. | S | Inventory | 10 |
| REQ-TRC-005 | Genealogy across repack/merge/split preserves lot/serial linkage. | S | Inventory | 10 |
| REQ-TRC-006 | Trace results are exportable as a report. | S | Reporting | 12 |

## 18. Quality / Quarantine (`REQ-QLT`) — Owner: Quality

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-QLT-001 | Quality-controlled items land in Quarantine/In-Inspection status on receipt. | S | Quality | 09 |
| REQ-QLT-002 | A Quality Order/Inspection records sampling, result (pass/fail), and inspector. | S | Quality | 09 |
| REQ-QLT-003 | Disposition on pass releases stock to Available (Status-Change ledger entry). | S | Quality | 09 |
| REQ-QLT-004 | Disposition on fail routes to Quarantine/Damaged/Scrap with reason. | S | Quality | 09 |
| REQ-QLT-005 | Quarantined stock is excluded from Available and from removal selection. | C | Quality | 09 |
| REQ-QLT-006 | Hold/Release can be applied to lots for quality/regulatory reasons. | S | Quality | 09 |
| REQ-QLT-007 | Expiry-past stock is auto-flagged and blocked from picking. | S | Quality | 09 |

## 19. Replenishment / Planning (`REQ-RPL`) — Owner: Replenishment

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-RPL-001 | A Replenishment Rule defines reorder point and reorder quantity per item/warehouse. | S | Replenishment | 11 |
| REQ-RPL-002 | Safety stock level is configurable and factored into replenishment suggestions. | S | Replenishment | 11 |
| REQ-RPL-003 | Lead time is recorded and used to inform reorder timing. | S | Replenishment | 11 |
| REQ-RPL-004 | When available ≤ reorder point, the system generates a replenishment suggestion. | S | Replenishment | 11 |
| REQ-RPL-005 | Internal replenishment (bulk→pick face) suggestions move stock within a warehouse. | S | Replenishment | 11 |
| REQ-RPL-006 | Min/max replenishment policy is supported alongside reorder-point policy. | S | Replenishment | 11 |
| REQ-RPL-007 | Demand forecasting / auto-PO generation is Future/optional. | F | Replenishment | — |

## 20. Valuation (`REQ-VAL`) — Owner: Inventory / Reporting

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-VAL-001 | Inventory valuation uses Weighted Average (WA) cost in v1. | S | Inventory | 11 |
| REQ-VAL-002 | Receipts update WA cost; issues consume at current WA cost. | S | Inventory | 11 |
| REQ-VAL-003 | Each ledger movement records cost impact for valuation reporting. | S | Inventory | 11 |
| REQ-VAL-004 | Stock valuation report shows value by item/warehouse/owner at a point in time. | S | Reporting | 12 |
| REQ-VAL-005 | Valuation reconciles to the ledger (rebuildable). | S | Inventory | 11 |
| REQ-VAL-006 | FIFO / LIFO / Standard cost valuation methods are Future/optional. | F | Inventory | — |
| REQ-VAL-007 | All money is `decimal`; currency comes from the legal entity. | C | Inventory | 11 |

## 21. Approvals / Workflow (`REQ-WFL`) — Owner: cross-cutting (per module)

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-WFL-001 | Documents follow states: Draft, Submitted, Approved, Rejected, Posted, Cancelled, Reversed. | S | (each module) | 12 |
| REQ-WFL-002 | Only Approved (or auto-approved) documents can be Posted to the ledger. | C | (each module) | 12 |
| REQ-WFL-003 | Posting is atomic and idempotent; re-posting the same doc is a no-op. | C | Inventory | 12 |
| REQ-WFL-004 | Posted documents are immutable; Cancel applies only pre-post; Reverse applies post-post. | C | (each module) | 12 |
| REQ-WFL-005 | Approval policies (thresholds, roles) are configurable per document type. | S | IdentityAccess | 12 |
| REQ-WFL-006 | State transitions are permission-gated and audit-logged. | C | Audit | 12 |
| REQ-WFL-007 | Rejected documents can be revised and resubmitted (new version), preserving history. | S | (each module) | 12 |

## 22. Notifications (`REQ-NOT`) — Owner: Notifications

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-NOT-001 | The system emits domain events for key transitions (received, shipped, low-stock, expiry-near). | S | Notifications | 12 |
| REQ-NOT-002 | Notifications can target users/roles in-app; channel delivery is pluggable. | S | Notifications | 12 |
| REQ-NOT-003 | Low-stock / reorder-point breaches raise notifications. | S | Notifications | 12 |
| REQ-NOT-004 | Expiry-approaching alerts are raised per configurable window. | S | Notifications | 12 |
| REQ-NOT-005 | Email/SMS/push external channels are Future/optional via Integrations. | F | Integrations | — |
| REQ-NOT-006 | Notification content is bilingual (AR/EN) per recipient locale. | S | Notifications | 12 |

## 23. Reporting / KPIs (`REQ-RPT`) — Owner: Reporting

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-RPT-001 | Stock-on-hand report by warehouse/location/item/lot/owner/status. | S | Reporting | 12 |
| REQ-RPT-002 | Stock movement/ledger report filterable by dimension and date range. | S | Reporting | 12 |
| REQ-RPT-003 | Inventory valuation report (WA) at a point in time. | S | Reporting | 12 |
| REQ-RPT-004 | Expiry/aging report (stock by remaining shelf life buckets). | S | Reporting | 12 |
| REQ-RPT-005 | Receiving/shipping throughput KPIs (counts, lines, on-time). | S | Reporting | 12 |
| REQ-RPT-006 | Inventory accuracy KPI from cycle-count variances. | S | Reporting | 12 |
| REQ-RPT-007 | Reports are paginated/streamed and never load unbounded datasets. | C | Reporting | 12 |
| REQ-RPT-008 | Reports honor org scoping and permissions. | C | Reporting | 12 |
| REQ-RPT-009 | Reports are exportable (CSV/JSON) for external BI. | S | Reporting | 12 |

## 24. Integrations (`REQ-ING`) — Owner: Integrations

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-ING-001 | Inbound/outbound integration boundary is explicit; no direct DB access by externals. | S | Integrations | 12 |
| REQ-ING-002 | Import of master data (items, partners, UOM) via API with validation and idempotency. | S | Integrations | 12 |
| REQ-ING-003 | Webhook/event publication for key domain events is available. | F | Integrations | 12 |
| REQ-ING-004 | ERP/e-commerce connectors are Future/optional adapters. | F | Integrations | — |
| REQ-ING-005 | Carrier/label and RFID/voice hardware integrations are Out-of-scope for v1. | F | Integrations | — |

## 25. API Requirements (`REQ-API`) — Owner: cross-cutting

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-API-001 | All business capability is exposed via a versioned REST API under `/api/v1`. | C | (platform) | 00 |
| REQ-API-002 | The API is the single source of truth for business rules; clients implement none. | C | (platform) | 00 |
| REQ-API-003 | Errors use Problem Details (RFC 9457) with stable machine-readable types. | C | (platform) | 00 |
| REQ-API-004 | State-changing endpoints accept an Idempotency-Key header and dedupe by it. | C | (platform) | 04 |
| REQ-API-005 | Writes use optimistic concurrency (ETag/rowversion) returning 409 on conflict. | C | (platform) | 04 |
| REQ-API-006 | Every collection endpoint is paginated (cursor or page) with bounded page size. | C | (platform) | 00 |
| REQ-API-007 | OpenAPI 3.1 document is generated in-box and kept accurate to the contract. | C | (platform) | 00 |
| REQ-API-008 | A correlation id is accepted/propagated and returned for every request. | C | (platform) | 00 |
| REQ-API-009 | Contract tests prove clients cannot bypass server-side rules. | C | QA | 13 |
| REQ-API-010 | Backward-compatible changes stay within `/api/v1`; breaking changes bump the version. | C | (platform) | 00 |

## 26. Security Requirements (`REQ-SEC`) — Owner: IdentityAccess

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-SEC-001 | Authentication is external OIDC; the API is a JWT resource server (Keycloak dev). | C | IdentityAccess | 01 |
| REQ-SEC-002 | No Duende; if self-issuing tokens, OpenIddict is used. | C | IdentityAccess | 01 |
| REQ-SEC-003 | Authorization is permission/claim based, least-privilege, per action. | C | IdentityAccess | 01 |
| REQ-SEC-004 | Roles map to permission sets (Receiver, Picker, Supervisor, Admin, etc.). | C | IdentityAccess | 01 |
| REQ-SEC-005 | All requests enforce `OrganizationId` scoping (tenant isolation). | C | IdentityAccess | 01 |
| REQ-SEC-006 | No secrets in the repository; secrets come from env/user-secrets/config store. | C | (platform) | 00 |
| REQ-SEC-007 | The system is designed against OWASP API Security Top 10 (2023). | C | Security | 13 |
| REQ-SEC-008 | Sensitive actions (override negative stock, reversal, adjustment) require elevated permission and are audited. | C | IdentityAccess/Audit | 06 |
| REQ-SEC-009 | Input is validated at trust boundaries; mass-assignment is prevented. | C | (platform) | 00 |
| REQ-SEC-010 | Rate limiting / abuse protection is applied to public endpoints. | S | (platform) | 13 |
| REQ-SEC-011 | Transport is TLS; tokens are validated (issuer, audience, expiry, signature). | C | IdentityAccess | 01 |
| REQ-SEC-012 | Audit log is tamper-evident append-only and covers security-relevant events. | C | Audit | 12 |

## 27. Audit (`REQ-AUD`) — Owner: Audit

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-AUD-001 | Every state-changing action writes an `AuditLogEntry` (who, what, when-UTC, before/after ref). | C | Audit | 12 |
| REQ-AUD-002 | Audit entries carry correlation id linking to ledger effects. | C | Audit | 12 |
| REQ-AUD-003 | Audit log is append-only and queryable by user/entity/date. | C | Audit | 12 |
| REQ-AUD-004 | Permission changes and login events are audited. | C | Audit | 12 |

## 28. Non-Functional Requirements (`REQ-NFR`) — Owner: platform

| ID | Statement | Tier | Owner | Phase |
|----|-----------|:----:|-------|:-----:|
| REQ-NFR-001 | Performance targets to verify (not guarantee): read p50 ≤ 100ms, p95 ≤ 300ms, p99 ≤ 800ms under nominal load. | C | platform | 13 |
| REQ-NFR-002 | Write/post targets to verify: p50 ≤ 150ms, p95 ≤ 500ms, p99 ≤ 1200ms. | C | platform | 13 |
| REQ-NFR-003 | Pagination is mandatory on all lists; unbounded queries are prohibited. | C | platform | 00 |
| REQ-NFR-004 | No N+1 query patterns; data access is reviewed and tested for it. | C | platform | 13 |
| REQ-NFR-005 | Observability: OpenTelemetry traces, metrics, logs correlated by correlation id. | C | platform | 00 |
| REQ-NFR-006 | Backup and restore procedures exist and are tested (RPO/RTO documented). | C | DevOps | 13 |
| REQ-NFR-007 | Migrations run cleanly from an empty database in CI. | C | DevOps | 00 |
| REQ-NFR-008 | Money/quantity use `decimal` with defined precision/scale; `double` is prohibited. | C | platform | 04 |
| REQ-NFR-009 | All timestamps stored UTC; localization at the edge. | C | platform | 00 |
| REQ-NFR-010 | Domain layer never references EF Core or ASP.NET (verified by ArchUnitNET). | C | platform | 00 |
| REQ-NFR-011 | Ledger reconciliation runs on a schedule and on demand, reporting drift. | C | Inventory | 04 |
| REQ-NFR-012 | The platform runs single-org standalone and evolves to multi-tenant without rewrite. | C | platform | 13 |
| REQ-NFR-013 | Availability target to verify: graceful degradation and health checks via Aspire/OTel. | S | DevOps | 13 |
| REQ-NFR-014 | Data retention/archival policy for ledger and audit is defined (append-only, archivable). | S | DevOps | 13 |
| REQ-NFR-015 | Localization: all user-facing text and domain terms available AR/EN; RTL/LTR safe. | C | platform | 12 |
| REQ-NFR-016 | Central naming: product codename changeable from one place (see charter §11). | C | platform | 00 |
| REQ-NFR-017 | Concurrency correctness under parallel posts is tested (no lost updates, no negative stock). | C | QA | 13 |
| REQ-NFR-018 | Testing: xUnit v3 unit/integration, Testcontainers for PostgreSQL, ArchUnitNET for boundaries. | C | QA | 00 |

---

## Traceability Note

Every requirement here is referenced by tier/phase in `SCOPE_MATRIX.md` and realized against aggregates in `DOMAIN_MODEL.md`. Requirement count in this baseline: **~200 across 28 areas** (Org 8, Whs 10, Itm 11, Uom 8, Dim 9, Ldg 12, Bal 8, Inb 10, Put 7, Int 9, Rmv 7, Out 9, Pik 8, Shp 7, Ret 6, Cnt 8, Trc 6, Qlt 7, Rpl 7, Val 7, Wfl 7, Not 6, Rpt 9, Ing 5, Api 10, Sec 12, Aud 4, Nfr 18).
