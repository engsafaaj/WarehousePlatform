# Domain Model — WarehousePlatform

> Baseline v1.0 — 2026-07-16. Conceptual (DDD) model. Terms are canonical per `DOMAIN_GLOSSARY_AR_EN.md`; requirements per `REQUIREMENTS.md`.
> **Rule:** the Domain layer never references EF Core or ASP.NET. Aggregates below are persistence-agnostic. `decimal` for all money/qty. UTC at rest.

---

## 0. Bounded Contexts / Modules

| Module | Owns | Key aggregates |
|--------|------|----------------|
| IdentityAccess | Users, roles, permissions, tenant scoping | User, Role, PermissionSet |
| Organizations | Org, legal entity, partners | Organization, LegalEntity, BusinessPartner |
| Warehouses | Topology | Warehouse (root) → Zone/Aisle/Rack/Level/Location |
| Catalog | Items, UOM, packaging | Item (root), UomConversion, PackagingLevel |
| Inventory | Ledger, balance, stock dimensions, valuation | InventoryLedgerEntry, StockBalance, StockValuation |
| Inbound | Receiving, putaway | ExpectedReceipt, PutawayTask |
| InternalOperations | Transfers, moves, adjustments, counting | TransferOrder, CountSheet |
| Outbound | Issue, reservation/allocation, pick/pack/ship | IssueOrder, Reservation, PickTask, Shipment |
| Returns | Customer/vendor returns | ReturnOrder |
| Quality | Inspection, quarantine, disposition | QualityOrder |
| Replenishment | Rules, suggestions | ReplenishmentRule |
| Reporting | Read models/KPIs | (query-side projections) |
| Integrations | External seam, imports | ImportBatch |
| Notifications | Events → recipients | Notification |
| Audit | Append-only audit log | AuditLogEntry |

## 1. Organization, Topology

Aggregates: **Organization** (root of tenancy), **LegalEntity**, **BusinessPartner**, **Warehouse** (topology root).

Invariants:
- Every entity carries `OrganizationId`; no cross-org reference (REQ-ORG-003, REQ-SEC-005).
- `Location.Code` unique within `Warehouse`; a Location has a `LocationType` (Storage, Dock, Staging, Quarantine, Receiving, Shipping, Virtual) (REQ-WHS-003/004).
- Topology identity (codes) is stable once stock has flowed through; rename keeps history (REQ-WHS-009).
- Virtual locations (InTransit, LossAdjustment, Inspection) exist to keep the ledger balanced (REQ-WHS-010).

```mermaid
classDiagram
  class Organization { +Guid Id; +string Name; +string DefaultLocale; +string TimeZone }
  class LegalEntity { +Guid Id; +string Name; +string TaxId; +string Currency }
  class BusinessPartner { +Guid Id; +PartnerType Type }
  class Warehouse { +Guid Id; +string Code; +string Name }
  class Zone { +Guid Id; +string Code }
  class Aisle { +Guid Id; +string Code }
  class Rack { +Guid Id; +string Code }
  class Level { +Guid Id; +string Code }
  class Location { +Guid Id; +string Code; +LocationType Type; +bool Blocked; +Capacity? Cap }
  Organization "1" --> "*" LegalEntity
  Organization "1" --> "*" BusinessPartner
  Organization "1" --> "*" Warehouse
  Warehouse "1" --> "*" Zone
  Zone "1" --> "*" Aisle
  Aisle "1" --> "*" Rack
  Rack "1" --> "*" Level
  Level "1" --> "*" Location
```

## 2. Catalog: Item, UOM, Packaging

Aggregates: **Item** (root; includes Variants, Barcodes), **UomConversion**, **PackagingLevel**. Value objects: **Barcode**, **UomCode**, **Capacity**, **Weight**, **Volume**.

Invariants:
- Item declares a base UOM; all quantities normalize to base qty (REQ-ITM-004, REQ-UOM-004).
- Tracking flags (lot/serial/expiry/quality) are internally consistent; serial-tracked ⇒ each serial qty = 1 (REQ-ITM-005, REQ-DIM-003).
- Barcodes unique within org; may encode a packaging level resolving to base qty (REQ-ITM-003, REQ-UOM-007).
- UOM conversions are exact decimal, versioned; changing a factor never retro-alters posted base qty (REQ-UOM-005/008).

```mermaid
classDiagram
  class Item { +Guid Id; +string Sku; +string NameEn; +string NameAr; +UomCode BaseUom; +bool LotTracked; +bool SerialTracked; +bool ExpiryTracked; +bool QualityControlled; +int? ShelfLifeDays }
  class Variant { +Guid Id; +string Sku }
  class Barcode { +string Value; +BarcodeType Type; +Guid? PackagingLevelId }
  class UomConversion { +UomCode From; +UomCode ToBase; +decimal Factor; +int Version }
  class PackagingLevel { +Guid Id; +string Name; +decimal QtyPerParent; +Guid? ParentId }
  Item "1" --> "*" Variant
  Item "1" --> "*" Barcode
  Item "1" --> "*" UomConversion
  Item "1" --> "*" PackagingLevel
```

## 3. Inventory Core: Stock Dimension, Ledger, Balance

### 3.1 StockDimension (value object / key)
The identity of any stock quantity — the join key for ledger and balance (REQ-DIM-001).

| Field | Type | Notes |
|-------|------|-------|
| OrganizationId | Guid | tenant |
| WarehouseId | Guid | |
| LocationId | Guid | may be virtual |
| ItemId / VariantId | Guid | |
| LotId | Guid? | when lot-tracked |
| SerialId | Guid? | when serial-tracked; qty=1 |
| Status | StockStatus | Available/Reserved/Allocated/Blocked/Quarantined/InTransit/InInspection/Damaged |
| OwnerId | Guid? | legal entity/partner |
| Expiry | DateOnly? | when expiry-tracked |
| HandlingUnitId | Guid? | license plate |

### 3.2 InventoryLedgerEntry (immutable, append-only) — REQ-LDG-001..012
Full field list (from the brief):

| Field | Type | Notes / invariant |
|-------|------|-------------------|
| Id | Guid | immutable |
| OrganizationId | Guid | tenant scope |
| WarehouseId | Guid | |
| MovementType | enum | Receipt, Putaway, Move, Reserve, Allocate, Issue, Ship, ReturnIn, AdjustPlus, AdjustMinus, StatusChange, Reversal |
| ReferenceType / ReferenceId | enum/Guid | source document |
| ItemId / VariantId | Guid | |
| FromLocationId | Guid? | source (null for pure receipt) |
| ToLocationId | Guid? | destination (null for pure issue/ship) |
| Quantity | decimal | entered quantity |
| Uom | UomCode | entered UOM |
| BaseQuantity | decimal | normalized; conserved across balanced moves |
| LotId | Guid? | |
| SerialId | Guid? | qty=1 when present |
| StatusBefore | StockStatus | |
| StatusAfter | StockStatus | |
| OwnerId | Guid? | |
| Expiry | DateOnly? | |
| HandlingUnitId | Guid? | |
| UserId | Guid | actor |
| TimestampUtc | DateTime | UTC only |
| ReasonCode | enum? | required for adjustments/overrides |
| CorrelationId | Guid | groups one operation's entries |
| IdempotencyKey | string | dedupes retries; one key ⇒ one effect |
| CostImpact | decimal? | WA valuation effect |
| ReversalOfEntryId | Guid? | set on reversal entries |

Invariants:
- Append-only: never updated/deleted (REQ-LDG-006).
- Balanced movement: for transfers/moves, source decrement + destination increment conserve total base qty; only Adjust± change totals (REQ-LDG-008).
- No-negative-available enforced at post time by default (REQ-LDG-009).
- Idempotency + correlation as above (REQ-LDG-010/011).

### 3.3 StockBalance (projection) — REQ-BAL-001..008
Keyed by StockDimension; exposes OnHand, Available, Reserved, Allocated, Blocked, Quarantined.

Invariants:
- `Available = OnHand − Reserved − Allocated − Blocked − Quarantined` (REQ-BAL-005).
- Balance is a projection: fully rebuildable from ledger; reconciliation reports 0 variance (REQ-BAL-003/004, REQ-NFR-011).
- Balance write is in the same unit of work as the ledger append (REQ-BAL-006).
- Optimistic concurrency (RowVersion) protects balance rows (REQ-BAL-008).

```mermaid
classDiagram
  class InventoryLedgerEntry { +Guid Id; +MovementType Type; +decimal BaseQuantity; +StockStatus Before; +StockStatus After; +DateTime TimestampUtc; +Guid CorrelationId; +string IdempotencyKey; +Guid? ReversalOfEntryId }
  class StockBalance { +decimal OnHand; +decimal Available; +decimal Reserved; +decimal Allocated; +decimal Blocked; +decimal Quarantined; +byte[] RowVersion }
  class StockDimension { +Guid ItemId; +Guid LocationId; +Guid? LotId; +Guid? SerialId; +StockStatus Status; +Guid? OwnerId; +DateOnly? Expiry }
  InventoryLedgerEntry ..> StockDimension : keyed by
  StockBalance ..> StockDimension : keyed by
  InventoryLedgerEntry "*" --> "1" StockBalance : projects into
```

### 3.4 Valuation
**StockValuation** tracks WA cost per Item/Warehouse/Owner. Receipts update WA; issues consume at current WA; each entry carries `CostImpact`. Reconciles to ledger (REQ-VAL-001..005).

## 4. Inbound & Putaway

Aggregates: **ExpectedReceipt** (root, with ReceiptLines), **PutawayTask**.

Invariants:
- Receiving posts Receipt entries at a receiving/dock location (REQ-INB-004).
- Over/under receipt flagged; reason/approval per policy (REQ-INB-005).
- Quality-controlled items receive into InInspection/Quarantine (REQ-INB-007).
- Putaway confirmation posts a Move entry receiving→storage; respects blocked locations (REQ-PUT-003/004).
- Posted receipt is immutable; correction via reversal + re-receipt (REQ-INB-009).

```mermaid
classDiagram
  class ExpectedReceipt { +Guid Id; +Guid SupplierId; +DocState State }
  class ReceiptLine { +Guid Id; +Guid ItemId; +decimal ExpectedQty; +decimal ReceivedQty; +Guid? LotId; +DateOnly? Expiry }
  class PutawayTask { +Guid Id; +Guid FromLocationId; +Guid ToLocationId; +decimal Qty; +TaskState State }
  ExpectedReceipt "1" --> "*" ReceiptLine
  ExpectedReceipt ..> PutawayTask : generates
```

## 5. Internal Operations

Aggregates: **TransferOrder** (with lines), **CountSheet** (with count lines), ad-hoc **Move** and **Adjustment** operations.

Invariants:
- Inter-warehouse transfer uses InTransit status/virtual location until received (REQ-INT-002).
- Adjustments require reason + permission and post to a virtual Loss/Adjustment location to stay balanced (REQ-INT-005/006).
- Negative adjustment cannot drive available below zero except by explicit permissioned override (REQ-INT-008, REQ-SEC-008).
- Count variance posts as Adjust± with reason and user after approval (REQ-CNT-005).

## 6. Outbound: Reservation, Allocation, Pick, Pack, Ship

Aggregates: **IssueOrder** (root, with lines), **Reservation**, **Allocation**, **PickTask**, **Package**, **Shipment**.

Invariants:
- Reservation → Reserved status (soft), Allocation → Allocated status (hard, specific stock) (REQ-OUT-002/003).
- Issue posts Issue entry decreasing on-hand; over-issue beyond available rejected — no negative stock (REQ-OUT-004/005).
- Cancel reservation/allocation releases stock to Available via ledger (REQ-OUT-007).
- Packing cannot exceed picked/allocated; ship posts Ship entry removing stock (REQ-SHP-003/004).
- Posted issue/shipment immutable; correction via reversal/return (REQ-OUT-009, REQ-SHP-007).

```mermaid
classDiagram
  class IssueOrder { +Guid Id; +Guid? CustomerId; +DocState State }
  class IssueLine { +Guid Id; +Guid ItemId; +decimal Qty; +decimal Fulfilled }
  class Reservation { +Guid Id; +decimal Qty }
  class Allocation { +Guid Id; +Guid LocationId; +Guid? LotId; +Guid? SerialId; +decimal Qty }
  class PickTask { +Guid Id; +Guid LocationId; +decimal Qty; +TaskState State }
  class Package { +Guid Id }
  class Shipment { +Guid Id; +Guid? CarrierId; +DocState State }
  IssueOrder "1" --> "*" IssueLine
  IssueLine "1" --> "*" Reservation
  IssueLine "1" --> "*" Allocation
  Allocation "1" --> "*" PickTask
  PickTask "*" --> "1" Package
  Package "*" --> "1" Shipment
```

## 7. Returns

Aggregate: **ReturnOrder** (customer return in / vendor return out).

Invariants: Return-In posts a ReturnIn entry to a return/inspection location, usually InInspection/Quarantined; disposition restocks (Available), scraps (Adjust−), or quarantines; original lot/serial linkage preserved (REQ-RET-002..005).

## 8. Quality

Aggregate: **QualityOrder** (with Inspection).

Invariants: quality-controlled stock lands Quarantine/InInspection; pass → Status-Change to Available; fail → Quarantine/Damaged/Scrap with reason; quarantined stock excluded from Available and removal (REQ-QLT-001..005).

## 9. Replenishment

Aggregate: **ReplenishmentRule** (reorder point, reorder qty, safety stock, lead time, min/max policy per item/warehouse). When available ≤ reorder point ⇒ suggestion (REQ-RPL-001..006).

## 10. Approvals / Document State Machine

All documents (ExpectedReceipt, TransferOrder, IssueOrder, ReturnOrder, QualityOrder, CountSheet, Adjustment) share the lifecycle. Only Approved documents post; Cancel is pre-post only; Reverse is post-post only (REQ-WFL-001..004).

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> Submitted : submit
  Submitted --> Approved : approve
  Submitted --> Rejected : reject
  Rejected --> Draft : revise (new version)
  Approved --> Posted : post (atomic, idempotent)
  Draft --> Cancelled : cancel
  Submitted --> Cancelled : cancel
  Approved --> Cancelled : cancel (pre-post only)
  Posted --> Reversed : reverse (creates reversing ledger entries)
  Cancelled --> [*]
  Reversed --> [*]
  Posted --> [*]
```

## 11. Stock Status State Machine

Status changes occur only via ledger movements, never by direct balance edit (REQ-DIM-008).

```mermaid
stateDiagram-v2
  [*] --> InInspection : receive quality-controlled
  [*] --> Available : receive normal
  InInspection --> Available : quality pass
  InInspection --> Quarantined : quality fail / hold
  InInspection --> Damaged : quality fail
  Available --> Reserved : reserve
  Reserved --> Available : cancel reservation
  Reserved --> Allocated : allocate
  Allocated --> Available : cancel allocation
  Allocated --> [*] : issue / ship (leaves warehouse)
  Available --> Blocked : block
  Blocked --> Available : unblock
  Available --> Quarantined : hold
  Quarantined --> Available : release
  Available --> InTransit : inter-warehouse transfer out
  InTransit --> Available : transfer received
  Damaged --> [*] : scrap (Adjust-)
```

## 12. Audit

Aggregate: **AuditLogEntry** — append-only (who, action, entity ref, before/after ref, TimestampUtc, CorrelationId). Covers every state-changing action and security events; correlated to ledger via CorrelationId (REQ-AUD-001..004).

## 13. Cross-Cutting Invariants (summary)

| # | Invariant | Enforced where | REQ |
|---|-----------|----------------|-----|
| I1 | No negative on-hand/available by default | Ledger post + balance | REQ-LDG-009, REQ-OUT-005 |
| I2 | Posted documents immutable; correction by reversal | Document post + state machine | REQ-WFL-004 |
| I3 | Ledger append-only | InventoryLedgerEntry | REQ-LDG-006 |
| I4 | Balance = projection of ledger (rebuildable, 0 variance) | Reconciliation | REQ-BAL-003 |
| I5 | Decimals with defined precision for money/qty | Value objects | REQ-NFR-008, REQ-VAL-007 |
| I6 | Serial unique within org+item; qty = 1 | Catalog/Inventory | REQ-DIM-003 |
| I7 | Idempotent posting; one key ⇒ one effect | Post pipeline | REQ-LDG-010, REQ-API-004 |
| I8 | Tenant isolation by OrganizationId | Every aggregate + query filter | REQ-ORG-003, REQ-SEC-005 |
| I9 | UTC storage | All timestamps | REQ-NFR-009 |
| I10 | Domain has no EF Core / ASP.NET refs | ArchUnitNET test | REQ-NFR-010 |
