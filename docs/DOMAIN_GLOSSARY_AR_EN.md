# Domain Glossary (AR / EN) — WarehousePlatform

> Baseline v1.0 — 2026-07-16. **Canonical** bilingual glossary. All docs, code identifiers (EN), and client UI (AR/EN) use these terms. RTL for Arabic, LTR for English.
> Columns: **Term (EN)** | **المصطلح (AR)** | **Definition** | **Notes / invariants**

---

## 1. Organization & Topology

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| Organization | المؤسسة | Top-level tenant; owner of all business data. | Every record carries `OrganizationId`; isolation enforced & tested. |
| Legal Entity | الكيان القانوني | A legal company under an org (tax id, currency). | May own stock (owner dimension); currency source for money. |
| Business Partner | الشريك التجاري | Supplier, customer, or carrier reference record. | Reference master data; not a tenant. |
| Site | الموقع | Physical location grouping one or more warehouses. | Belongs to one org. |
| Warehouse | المخزن / المستودع | A stock-holding facility within a site. | Contains the location hierarchy. |
| Zone | المنطقة | Functional area within a warehouse. | Grouping (fast/slow, temperature). |
| Aisle | الممر | Row within a zone. | Topology node. |
| Rack | الرف | Storage rack within an aisle. | Topology node. |
| Level | المستوى | Shelf level within a rack. | Topology node. |
| Bin / Location | الموقع التخزيني / الخانة | Smallest addressable storage place. | Unique code within warehouse; typed. |
| Dock | الرصيف | Loading/unloading point. | Special location type. |
| Staging | منطقة التجهيز | Temporary hold before putaway/shipping. | Special location type. |
| Quarantine | الحجر / منطقة الحجر | Location/status for held/inspected stock. | Excluded from Available and removal. |
| Receiving Location | موقع الاستلام | Where received stock first lands. | Source for putaway. |
| Shipping Location | موقع الشحن | Where stock waits to be dispatched. | Destination for picking. |
| Virtual Location | موقع افتراضي | Non-physical location for transit/adjustment. | Keeps ledger balanced (in-transit, loss/adjustment). |

## 2. Items & Units

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| Item | الصنف | A stock-keeping product master record. | Declares base UOM and tracking flags. |
| SKU | رمز الصنف (SKU) | Stock Keeping Unit identifier. | Unique within org. |
| Variant | المتغير | A variation of an item (size/color) with own SKU. | Own barcode; shares item family. |
| Barcode | الباركود | Scannable code (EAN/UPC/Code128/QR). | Unique within org; may encode packaging level. |
| UOM (Unit of Measure) | وحدة القياس | Unit in which quantity is expressed. | Base UOM per item; others convert to it. |
| UOM Conversion | تحويل وحدة القياس | Exact decimal factor between a UOM and base. | Versioned; never retro-alters posted base qty. |
| Base Quantity | الكمية الأساسية | Quantity normalized to the item base UOM. | Stored on every movement; conserved. |
| Packaging Level | مستوى التعبئة | Each/inner/case/pallet nesting with qty per parent. | Resolves to base qty on scan. |
| Handling Unit / License Plate (LP) | وحدة المناولة / اللوحة | A grouping of stock that moves as one unit. | Preserves inner dimensions on move. |
| Shelf Life | مدة الصلاحية | Total life of an item from production. | Drives FEFO and receipt rejection thresholds. |

## 3. Stock Dimensions & Status

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| Stock Dimension | أبعاد المخزون | The tuple identifying a stock quantity. | Org, warehouse, location, item, lot, serial, status, owner, expiry, LP. |
| Lot / Batch | الدفعة | A production batch grouping units. | Unique within org+item; captured when lot-tracked. |
| Serial | الرقم التسلسلي | A unique identifier for a single unit. | Unique within org+item; quantity is exactly 1. |
| Expiry | الصلاحية / تاريخ الانتهاء | Expiration date of stock. | Drives FEFO; expired stock blocked from picking. |
| Owner | المالك | Legal entity/partner owning the stock. | 3PL scenario; scopes balances. |
| Stock Status | حالة المخزون | Disposition state of a stock quantity. | Enumerated below; changed only via ledger. |
| On-hand | الرصيد الفعلي | Total physical quantity present. | Sum of all statuses at a dimension. |
| Available | المتاح | Quantity free to reserve/allocate. | = On-hand − Reserved − Allocated − Blocked − Quarantined. |
| Reserved | محجوز | Soft-held against an order. | Reduces Available; releasable. |
| Allocated | مخصص | Hard-committed specific stock to an order. | Reduces Available; specific lot/serial/location. |
| Blocked | محظور | Stock prevented from movement. | Excluded from Available. |
| Quarantined | محجوز صحياً / في الحجر | Held pending quality disposition. | Excluded from Available and removal. |
| In-Transit | قيد النقل | Moving between warehouses. | Held in virtual/transit until received. |
| In-Inspection | قيد الفحص | Awaiting quality result. | Not Available. |
| Damaged | تالف | Unusable stock. | Routed to scrap/adjustment. |

## 4. Ledger & Balance

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| Inventory Ledger | دفتر حركات المخزون | Immutable append-only record of all stock changes. | Source of truth; never updated/deleted. |
| Ledger Entry | قيد الحركة | One immutable stock-change record. | Full field set incl. correlation & idempotency keys. |
| Stock Balance | الرصيد | Projection of the ledger by dimension. | Rebuildable; must reconcile to ledger (0 variance). |
| Movement Type | نوع الحركة | Category of a ledger entry. | Receipt, Putaway, Move, Reserve, Allocate, Issue, Ship, Return-In, Adjust±, Status-Change, Reversal. |
| Posting | الترحيل | Committing a document's effects to the ledger. | Atomic, idempotent; only Approved docs post. |
| Reversal | العكس / القيد العكسي | A new entry that undoes a prior posted entry. | Corrections are by reversal, never edit. |
| Adjustment | التسوية | Deliberate stock correction (+/−). | Reason + permission required; posts to virtual loss/adjustment. |
| Reconciliation | المطابقة | Comparing balance projection to ledger sum. | Runs on schedule/demand; reports drift. |
| Cost Impact | الأثر التكلفة | Valuation effect of a movement (WA). | `decimal`; recorded per entry. |

## 5. Operations

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| Receiving | الاستلام | Accepting incoming stock into the warehouse. | Posts Receipt entries. |
| Expected Receipt (ASN) | إشعار استلام متوقع | Advance notice of expected inbound stock. | Basis for receiving; over/under flagged. |
| Putaway | التخزين / الترفيف | Moving received stock to storage. | Posts Move entry receiving→storage. |
| Transfer Order | أمر تحويل | Planned move of stock between locations/warehouses. | Uses in-transit for inter-warehouse. |
| Move | النقل | Ad-hoc relocation of stock. | Posts Move entry. |
| Reservation | الحجز | Soft-holding available stock for an order. | Reserved status; releasable. |
| Allocation | التخصيص | Committing specific stock to an order. | Allocated status. |
| Picking | الالتقاط / التجميع | Collecting stock to fulfill an order. | Validates scanned dimensions vs task. |
| Packing | التعبئة / التغليف | Grouping picked stock into packages. | Cannot exceed picked/allocated qty. |
| Shipping | الشحن | Dispatching packages/shipments out. | Posts Ship entry; removes from warehouse. |
| Issue | الصرف / الإصدار | Reducing on-hand to fulfill demand. | Posts Issue entry; no negative stock. |
| Return | الإرجاع / المرتجع | Inbound stock coming back from a customer. | Posts Return-In; usually In-Inspection. |
| Disposition | التصرف / القرار | Decision on held/returned stock. | Restock / scrap / quarantine. |
| Replenishment | إعادة التزويد / التعبئة | Refilling stock (internal or reorder). | Reorder point / min-max driven. |

## 6. Strategies, Counting & Traceability

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| FIFO | الوارد أولاً يصرف أولاً | First In, First Out removal. | By receipt/created date. |
| FEFO | الأقرب انتهاءً يصرف أولاً | First Expired, First Out removal. | By expiry; default for expiry-tracked items. |
| LIFO | الوارد أخيراً يصرف أولاً | Last In, First Out removal. | Optional strategy. |
| Removal Strategy | استراتيجية السحب | Rule choosing which stock to consume. | Never picks blocked/quarantined/expired. |
| Cycle Count | الجرد الدوري | Counting a subset without stopping operations. | Variance → adjustment. |
| Full / Physical Count | الجرد الكلي | Counting the whole warehouse. | May freeze movements. |
| Variance | الفرق / الانحراف | Counted minus expected quantity. | Reviewed; posts as Adjust±. |
| Trace Forward | التتبع الأمامي | Where a lot/serial went (issues/shipments). | From ledger + correlation ids. |
| Trace Backward | التتبع الخلفي | Where a lot/serial came from (receipts). | From ledger. |
| Recall | الاستدعاء / سحب المنتج | Retrieving a defective lot from the market. | Lists on-hand + past recipients. |
| Genealogy | النسب / السلسلة | Lot/serial lineage across repack/merge/split. | Linkage preserved. |

## 7. Planning & Valuation

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| Reorder Point | نقطة إعادة الطلب | Available level triggering replenishment. | ≤ point ⇒ suggestion raised. |
| Safety Stock | مخزون الأمان | Buffer stock against demand/lead variability. | Factored into suggestions. |
| Lead Time | مدة التوريد | Time from order to availability. | Informs reorder timing. |
| Min/Max Policy | سياسة الحد الأدنى/الأقصى | Replenish to max when below min. | Alternative to reorder point. |
| Weighted Average (WA) | المتوسط المرجح | Valuation method averaging cost by quantity. | Only valuation method in v1. |
| Valuation | التقييم | Monetary value of inventory. | `decimal`; reconciles to ledger. |

## 8. Governance & Cross-cutting

| Term (EN) | المصطلح (AR) | Definition | Notes / invariants |
|-----------|-------------|------------|--------------------|
| Approval Workflow | سير الاعتماد | Document lifecycle with approval gates. | Draft→Submitted→Approved/Rejected→Posted→Cancelled/Reversed. |
| Idempotency | عدم التكرار / الحيادية التكرارية | Property that a repeated request has one effect. | Idempotency-Key header; one key ⇒ one ledger effect. |
| Correlation ID | معرّف الارتباط | Id grouping all effects of one operation. | Propagated across ledger, audit, traces. |
| Optimistic Concurrency | التزامن المتفائل | Conflict detection via version/ETag. | 409 on stale write. |
| Problem Details | تفاصيل المشكلة | RFC 9457 machine-readable error format. | Stable error `type`. |
| Audit Log | سجل التدقيق | Append-only record of who did what when. | UTC; correlated to ledger. |
| Multi-tenant | متعدد المستأجرين | Multiple orgs on shared DB with scoping. | `OrganizationId` isolation, tested. |
| Permission | الصلاحية | Right to perform a specific action. | Least-privilege; sensitive actions elevated. |
| Role | الدور | Named set of permissions. | Receiver, Picker, Supervisor, Admin, etc. |
| UTC | التوقيت العالمي المنسق | Coordinated Universal Time. | All timestamps stored in UTC. |

---

**Usage rule:** Code identifiers use the English term (PascalCase). Client UI resolves the localized term by resource key; Arabic renders RTL. New domain concepts must be added here (AR + EN) before use.
