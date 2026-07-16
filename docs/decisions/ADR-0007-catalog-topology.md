# ADR-0007 — Catalog & warehouse topology: UOM model, location addressing, tracking-flag lifecycle

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0004 (inventory ledger), ADR-0006 (tenancy)

## Context
PHASE-03 models the master data the ledger depends on. Three decisions shape how the ledger will behave: how UOM conversions are structured, how locations are addressed and how deep the topology goes, and when an item's lot/serial/expiry tracking flags may change.

## Decision

1. **UOM conversions use a star model rooted at the item's base UOM.** Each `ItemUomConversion` maps an
   alternate UOM directly to the base UOM with a `numeric(18,6)` factor. Any quantity converts to base in
   one hop. This makes cycles and contradictions structurally impossible (rather than needing a graph
   validator): the only rejections are factor ≤ 0, a conversion on the base UOM itself, or a duplicate
   UOM. Pack quantities (`ItemPackagingLevel.QuantityInBase`) are likewise expressed in base units.

2. **Topology below the warehouse is optional; locations carry the address.** Modeled entities are
   `Warehouse` → (optional) `Zone` → `Location`, plus `Dock`. Aisle/rack/level/bin are optional string
   segments on the `Location`, not separate CRUD entities. A location may attach directly to a zone (or to
   the warehouse) — deep hierarchies are opt-in, avoiding forced setup screens. `Location.Code` is unique
   per warehouse; `LocationType` (storage/pick/bulk/staging/quarantine/damage/dock/receiving/shipping)
   drives downstream logic. Aisle/rack/level can be promoted to first-class entities later without
   reshaping stock data.

3. **Tracking-flag lifecycle.** `Item.LotTracked` / `SerialTracked` / `ExpiryTracked` change ONLY through
   a dedicated operation (`POST /items/{id}/tracking-flags`) gated by the distinct
   `catalog.item.tracking.change` permission — never via the normal item update. While the item has zero
   inventory movements the change applies freely; once movements exist, the same operation must pass a
   "no movements" guard (hard-enforced in PHASE-04, where the ledger exists). This keeps the ledger's
   assumptions about an item's tracking dimensions stable.

## Consequences
- Conversions are simple, cycle-free, and cheap to resolve/cache; multi-level packaging is expressed
  against the base unit, matching how the ledger will store base quantities.
- Fewer topology tables to build and migrate now; addressing is still expressive and unique per warehouse.
- Tracking flags cannot drift after movements exist, preventing a whole class of inventory corruption.

## Alternatives considered
- **Arbitrary conversion graph with cycle detection**: more flexible but needs a validator and invites
  inconsistency; rejected in favor of the star model.
- **Full zone→aisle→rack→level→bin entity hierarchy with CRUD each**: heavy setup, rarely used to full
  depth; deferred (segments on the location suffice, promotable later).
- **Allowing tracking flags on the normal PATCH**: too easy to change after movements; rejected.
