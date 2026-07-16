# WMS Requirements Research — Capability Synthesis

> Purpose: a focused synthesis of WMS / inventory-management requirements for **WarehousePlatform**, grounded in the competitor findings (`COMPETITOR_ANALYSIS.md`) and WMS best practice. It defines the canonical **capability domains**, separates **table stakes** from **advanced**, fixes the **domain concepts** that the model must get right, and ends with a **capability tiering table** that the PHASE files and `SCOPE_MATRIX` reference by ID.
>
> This is a requirements/architecture research doc, not a build plan. Bilingual note: operator-facing terms carry an Arabic gloss where the floor team uses Arabic.

## 1. Canonical capability domains

The platform's modules (IdentityAccess, Organizations, Warehouses, Catalog, Inventory, Inbound, InternalOperations, Outbound, Returns, Quality, Replenishment, Reporting, Integrations, Notifications, Audit) map onto these functional domains:

| Domain | What it covers | Owning module(s) |
|---|---|---|
| **Inbound** (استلام) | POs/ASNs, receipt, inspection handoff, putaway | Inbound, Quality |
| **Storage / Putaway** (تخزين) | Location model, putaway strategies, capacity | Warehouses, Inventory |
| **Internal operations** (عمليات داخلية) | Moves, transfers, consolidation, replen tasks | InternalOperations, Inventory |
| **Outbound** (صرف/شحن) | Reservation, allocation, pick/pack/ship, loads | Outbound |
| **Returns** (مرتجعات) | RMA, return receipt, disposition | Returns, Quality |
| **Counting** (جرد) | Cycle counts, physical inventory, adjustments | Inventory |
| **Tracking** | Lot / serial / expiry dimensions | Inventory, Catalog |
| **Quality / Quarantine** (جودة/حجر) | Inspection, holds, blocked/quarantine status | Quality |
| **Replenishment / Planning** | Reorder points, min/max, replen triggers | Replenishment |
| **Valuation** | Cost layers, valuation method (separate from picking) | Inventory, Reporting |
| **Approvals** | Workflow gates on sensitive ops (adjustments, write-offs) | (cross-cutting) |
| **Notifications** | Alerts: low stock, expiry, exceptions | Notifications |
| **Reporting** | Operational + analytical views over the ledger | Reporting |

## 2. Table stakes vs advanced

**Table stakes** — a warehouse cannot operate without these; every competitor from inFlow up has them: item master, multi-location stock, receive against PO, basic putaway, reservation + pick/pack/ship, stock adjustment, cycle count, reorder alerts, barcode scan, and per-item lot/serial/expiry *when enabled*.

**Advanced** — differentiators that enterprise products (D365/SAP/Oracle) carry and SMB tools lack: wave/batch/cluster picking, directed putaway strategies, handling units / license plates, cross-dock, catch-weight, task interleaving, VAS, deep quality inspection plans, multi-client 3PL billing. Per the competitor principles, these ship **as optional modules, never mandatory**.

## 3. Key domain concepts (get these right)

- **Immutable ledger vs quantity field.** Stock is an **append-only inventory ledger** (every receipt/move/pick/adjust is an event); the on-hand quantity is a **projection** (Stock Balance) derived from it, **rebuildable/reconcilable** from the ledger. A mutable `quantity` column is the classic anti-pattern — no audit trail, races, silent drift. The ledger is the source of truth; the balance is cache.
- **Stock dimensions.** On-hand is keyed by a tuple: OrganizationId × Item × Location × Lot? × Serial? × Status. "Quantity of X" is meaningless without its dimensions. Tracking flags decide which dimensions are active per item.
- **UOM conversions.** Items carry a base UOM plus purchase/sell/stock UOMs with **documented conversion factors**; store in base UOM, convert at edges. Use `decimal` with documented precision (never float) for quantity and money.
- **Handling units / license plates (LPN).** A container that groups stock and moves as one unit. **Advanced/optional** — the model reserves the concept without forcing it on simple sites.
- **FEFO vs FIFO vs valuation separation.** *Picking strategy* (FEFO = first-expiry-first-out, FIFO) is **independent** of *valuation method* (FIFO/weighted-average cost layers). Conflating them is a common bug: what you pick physically ≠ how you cost it. Keep removal strategy and cost layering as separate concerns.
- **Negative stock policy.** Explicit, per-warehouse/per-item policy: **block** vs **allow-with-flag**. Default **block**; allowing negative is a deliberate, audited exception (e.g. backflush timing). Never silently permit.
- **Blind counting.** Cycle counts hide expected quantity from the counter to prevent bias; variance is computed on submission and gated by approval before it hits the ledger.
- **Idempotency for warehouse ops.** Scanner networks retry. Sensitive operations (receipt confirm, pick confirm, adjustment) carry **idempotency keys** so a replayed request produces one ledger entry, not two. Pairs with optimistic concurrency (row version / ETag).
- **Reservation vs allocation.** **Reservation** = a soft claim on quantity for an order (reduces available-to-promise). **Allocation** = binding that claim to *specific* stock (location/lot/serial) for picking. Two distinct states; skipping the distinction breaks partial picks, substitutions, and ATP math.

## 4. Cross-cutting requirements

- **Multi-tenant isolation**: shared DB + `OrganizationId` row-level scoping to start; boundaries enforced in tests; DB/schema-per-org kept as future options.
- **Time & money**: UTC storage, display in user timezone; `decimal` for money/qty with documented precision.
- **Errors**: Problem Details (RFC 9457) with stable machine-readable codes, Correlation IDs.
- **Approvals** gate adjustments, write-offs, and negative-stock exceptions.

## 5. Capability tiering table

Tier IDs are stable and referenced by the PHASE files and `SCOPE_MATRIX`. **Core** = MVP first-receipt-to-ship; **Standard** = a real single-site warehouse; **Advanced** = optional enterprise modules; **Future** = post-1.0; **Out-of-scope** = explicitly not building.

| ID | Capability | Tier | Domain | Notes |
|---|---|---|---|---|
| CAP-001 | Item/catalog master + UOM conversions | Core | Catalog | base UOM, decimal precision |
| CAP-002 | Multi-location stock (hierarchical) | Core | Warehouses/Inventory | locations, no route sprawl |
| CAP-003 | Immutable inventory ledger + balance projection | Core | Inventory | rebuildable, source of truth |
| CAP-004 | Receive against PO/ASN | Core | Inbound | first-receipt in minutes |
| CAP-005 | Basic putaway to location | Core | Inbound/Inventory | default strategy |
| CAP-006 | Reservation → allocation | Core | Outbound | ATP-aware |
| CAP-007 | Pick / pack / ship | Core | Outbound | simple flow |
| CAP-008 | Stock adjustment (approval-gated) | Core | Inventory | ledger event |
| CAP-009 | Cycle count (blind) | Core | Inventory | variance + approval |
| CAP-010 | Barcode scan (worker app) | Core | InternalOperations | plain-language UI |
| CAP-011 | Reorder-point / low-stock alerts | Core | Replenishment/Notifications | Zoho-style clarity |
| CAP-012 | Lot / serial / expiry tracking (per-item flag) | Standard | Inventory/Catalog | correctable before movements |
| CAP-013 | FEFO removal strategy | Standard | Inventory | separate from valuation |
| CAP-014 | Quality / quarantine (inventory status) | Standard | Quality | available/blocked/quarantine |
| CAP-015 | Returns / RMA + disposition | Standard | Returns | ties to Quality |
| CAP-016 | Internal transfers / moves | Standard | InternalOperations | ledger events |
| CAP-017 | Valuation (FIFO / weighted-avg layers) | Standard | Inventory/Reporting | separate from picking |
| CAP-018 | Operational + analytical reporting | Standard | Reporting | over the ledger |
| CAP-019 | Physical inventory (full count) | Standard | Inventory | period close |
| CAP-020 | Directed putaway strategies | Advanced | Inventory | optional module |
| CAP-021 | Wave / batch / cluster picking | Advanced | Outbound | optional |
| CAP-022 | Handling units / license plates (LPN) | Advanced | Inventory | optional |
| CAP-023 | Cross-dock | Advanced | Inbound/Outbound | optional |
| CAP-024 | Deep quality inspection plans | Advanced | Quality | optional |
| CAP-025 | Catch-weight | Advanced | Inventory | optional |
| CAP-026 | Multi-client / 3PL billing | Future | Organizations/Integrations | post-1.0 |
| CAP-027 | DB-per-org / schema-per-org isolation | Future | (platform) | option beyond row-level |
| CAP-028 | Self-issued tokens (OpenIddict) | Future | IdentityAccess | if we stop consuming external OIDC |
| CAP-029 | Transport / yard / dock scheduling | Out-of-scope | — | not a WMS core for 1.0 |
| CAP-030 | Labor management / incentive payroll | Out-of-scope | — | not building |
| CAP-031 | Full ERP (GL, AP/AR, manufacturing) | Out-of-scope | — | integrate, don't rebuild |

## 6. How this grounds the plan

- **Core tier = the inFlow/Zoho bar**: reach first receipt-to-ship without touching advanced config (anti-pattern rejected: no setup-screen gauntlet).
- **Standard tier = a real warehouse**: lot/serial/expiry, quality status, FEFO, valuation, returns — the D365-precision items, made available without being mandatory.
- **Advanced tier = SAP/Oracle depth as optional modules**: LPN, waves, directed putaway, deep QC — reserved in the model, shipped only when needed.
- The **ledger-first, dimensions, reservation-vs-allocation, and idempotency** concepts are non-negotiable foundations — cutting corners there is the expensive kind of mistake, so they land in Core even though they're "plumbing."
