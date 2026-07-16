# PHASE-03 — Catalog & Warehouse Topology

> **STATUS: COMPLETE (with Docker caveats) — 2026-07-16.** Build clean (0 warnings); 60 tests pass, 1 Docker-gated skip. Catalog (items/barcodes/UOM/packaging/categories/reason-codes) + warehouse topology (warehouses/zones/locations/docks) with ~30 permission-guarded endpoints, injection-safe CSV import/export, and the tracking-flag lifecycle. Migration for 11 tables verified via idempotent SQL. Deviations: star UOM model, optional topology depth (address segments on location), CSV import synchronous (async jobs + Excel deferred), some CRUD niceties deferred — see [ADR-0007](../decisions/ADR-0007-catalog-topology.md), [.agent/CURRENT_PHASE.md](../../.agent/CURRENT_PHASE.md).

## 1. Phase name
Catalog & Warehouse Topology.

## 2. Goal
Model the master data the inventory engine depends on: Items with categories and multiple barcodes, Units of Measure with conversions, packaging levels, and the physical warehouse hierarchy (warehouse → zone → aisle → rack → level → bin/location) plus docks and reason codes. Provide permission-guarded CRUD, initial import/export, and OpenAPI docs. Establish the rule that an item's serial/lot tracking flag is freely correctable **before** any movement exists and only changeable via a controlled migration afterward.

## 3. Why it comes in this order
Inventory (PHASE-04) posts movements against items and locations; it cannot exist without the item catalog, UOM conversions, and a location hierarchy to reference. Getting tracking flags, UOM, and location addressing right now avoids destructive reshaping of the ledger later.

## 4. Prerequisites
PHASE-02 (auth, tenancy scoping, audit, permissions). `UserWarehouseAccess` table exists; now the referenced `warehouses` become real.

## 5. In-scope
- Catalog: `Item`, `Category` (hierarchy), `Barcode` (multiple per item, typed EAN13/UPC/Code128/QR/internal), `UnitOfMeasure`, `UomConversion`, `PackagingLevel` (each/inner/case/pallet with pack quantities), item attributes (tracking flags, shelf-life days, storage conditions, hazard class, ABC class), item status (active/blocked/discontinued).
- Warehouses: `Warehouse`, `Zone`, `Aisle`, `Rack`, `Level`, `Bin/Location` (addressable, with type: storage/pick/bulk/staging/quarantine/damage/dock), `Dock`, location capacity/attributes.
- `ReasonCode` catalog (movement/adjustment/scrap/return reasons) scoped by usage.
- Import/export (CSV/Excel) for items, barcodes, UOM, locations — validated, permissioned.
- Permission-guarded CRUD for all above; OpenAPI docs.

## 6. Out-of-scope
- Any stock quantity, ledger, or movement (PHASE-04).
- Slotting optimization, capacity-based putaway rules beyond static attributes (later).
- Pricing/costing master (cost enters via inventory/valuation later); supplier catalog linkage (Integrations/Inbound).

## 7. Affected modules
Catalog, Warehouses (created/expanded). Consumes IdentityAccess (permissions), Organizations (tenant), Audit.

## 8. Expected files/projects
- `Modules/Catalog/{Domain,Application,Infrastructure,Contracts}` — Item aggregate, Category, Barcode, UOM, conversions, packaging, reason codes, import/export services.
- `Modules/Warehouses/{Domain,Application,Infrastructure,Contracts}` — Warehouse aggregate + topology entities, dock, location addressing/value objects (`LocationCode`), capacity attributes.
- Shared `ImportExport` helpers in BuildingBlocks (CSV/Excel read/write, validation result model).

## 9. Domain rules
- **Tracking flag correctability**: `Item.LotTracked` / `Item.SerialTracked` / `Item.ExpiryTracked` are freely editable while the item has **zero** inventory movements. Once any movement exists, they are locked; changing them requires a controlled, explicit migration operation (dedicated endpoint + reason + audit), not a normal PATCH. PHASE-04 enforces the "movements exist" check; PHASE-03 defines and guards the flag semantics and the "no movements yet" fast path.
- UOM conversions form a consistent graph rooted at a base UOM per item; conversions are `decimal(18,6)`; cyclic/contradictory conversions rejected.
- A barcode is unique per organization; one item may have many barcodes; exactly one primary barcode.
- Location codes are unique per warehouse; a location belongs to exactly one parent in the hierarchy; special location types (quarantine/damage/staging/dock) flagged for downstream logic.
- Categories form a tree (no cycles); an item has exactly one primary category.
- Reason codes are typed and cannot be deleted once referenced (soft-deactivate instead).

## 10. Expected API endpoints
- Items: `GET/POST /api/v1/items`, `GET/PATCH/DELETE /api/v1/items/{id}`, `POST /api/v1/items/{id}/barcodes`, `DELETE /api/v1/items/{id}/barcodes/{barcodeId}`, `POST /api/v1/items/{id}/tracking-flags` (guarded controlled change), `GET /api/v1/items/{id}/uom-conversions`, `PUT /api/v1/items/{id}/uom-conversions`.
- Categories: `GET/POST /api/v1/categories`, `GET/PATCH/DELETE /api/v1/categories/{id}`.
- UOM: `GET/POST /api/v1/uoms`, `GET/PATCH /api/v1/uoms/{id}`.
- Packaging: `GET/PUT /api/v1/items/{id}/packaging-levels`.
- Warehouses/topology: `GET/POST /api/v1/warehouses`, `GET/PATCH /api/v1/warehouses/{id}`, nested `.../zones`, `.../aisles`, `.../racks`, `.../levels`, `.../locations`, `.../docks` (CRUD), `GET /api/v1/warehouses/{id}/locations?type=`.
- Reason codes: `GET/POST /api/v1/reason-codes`, `PATCH /api/v1/reason-codes/{id}`.
- Import/export: `POST /api/v1/imports/{entity}` (multipart), `GET /api/v1/imports/{jobId}`, `GET /api/v1/exports/{entity}` (CSV/Excel).

## 11. Database changes
Tables (all tenant-scoped, row-versioned where mutable): `categories`, `items`, `item_barcodes`, `units_of_measure`, `item_uom_conversions`, `item_packaging_levels`, `reason_codes`, `warehouses`, `zones`, `aisles`, `racks`, `levels`, `locations`, `docks`, `import_jobs`. Uniqueness: `item_barcodes(organization_id, code)`, `locations(warehouse_id, code)`, `items(organization_id, sku)`. Indexes for lookups by SKU/barcode/category/location-type. `numeric(18,6)` for conversion factors and pack quantities; capacity as `numeric(18,4)`.

## 12. Security requirements
Permissions: `catalog.item.read/write`, `catalog.uom.write`, `warehouse.topology.read/write`, `catalog.reasoncode.write`, `catalog.import`, `catalog.export`, and a distinct `catalog.item.tracking.change` for the controlled tracking-flag change. Warehouse topology writes require warehouse-scoped access. All reads/writes org-scoped. Import files size-limited and content-validated (no formula injection in CSV/Excel export — sanitize leading `= + - @`).

## 13. Logging & observability
Audit every create/update/delete of master data (before/after where meaningful), especially tracking-flag changes and reason-code deactivation. OTel spans for import/export jobs with row counts and validation-failure counts. Metrics: import success/failure rows, export size.

## 14. Test cases
- Create item with multiple barcodes; duplicate barcode across items in same org ⇒ 409.
- UOM conversion graph: valid multi-hop conversion resolves; contradictory/cyclic conversion ⇒ 400.
- Packaging levels: case = 12 each, pallet = 40 case; quantity math consistent.
- Location addressing: duplicate location code in same warehouse ⇒ 409; hierarchy parent must exist.
- **Tracking flag**: item with zero movements — flip `SerialTracked` true→false via normal path succeeds; (contract for) item with movements — normal PATCH blocked, controlled endpoint required (full enforcement asserted again in PHASE-04).
- Category tree: creating a cycle ⇒ 400; deleting a category with items ⇒ 409/soft rules.
- Import: valid CSV imports N items; malformed rows reported per-row without aborting the whole job; export escapes formula-injection characters.
- Tenant isolation: Org A cannot read/write Org B items, locations, reason codes.
- Authorization: user without `catalog.item.write` ⇒ 403; topology write without warehouse scope ⇒ 403.

## 15. Performance considerations
Barcode and SKU lookups indexed (used heavily by clients/scanning). Location listing by type paginated. Import processed in batches with bulk insert; large imports as background jobs (`import_jobs`) rather than synchronous requests. Conversion resolution cached per item.

## 16. Migration considerations
Schema is foundational for PHASE-04 — get numeric precision and uniqueness right now. The controlled tracking-flag change is itself a data operation to be designed here (endpoint + audit) even though its "movements exist" guard is fully wired in PHASE-04. Migrations apply from empty DB; seed common UOMs and reason-code types optionally.

## 17. Documentation updates
OpenAPI for all catalog/topology endpoints. `docs/GLOSSARY.md` (item, SKU, UOM, packaging level, location, dock, reason code). ADRs: location addressing scheme, UOM conversion model, tracking-flag lifecycle rule. `CHANGELOG.md`, brain files.

## 18. Risks
- **Wrong UOM/precision decisions** cascade into ledger errors. Mitigation: `decimal(18,6)` conversions, explicit base UOM, tests.
- **Tracking-flag changed after movements** would corrupt inventory. Mitigation: the lock + controlled-migration rule, enforced hard in PHASE-04.
- **CSV/Excel injection** on export. Mitigation: sanitize export cells.
- **Over-deep topology** nobody uses. Mitigation: hierarchy optional below warehouse; locations can attach directly to a zone if aisles/racks unused.

## 19. Step-by-step implementation plan
1. UOM + conversions aggregate and endpoints; conversion graph validation.
2. Category tree; Item aggregate with tracking flags, attributes, status; barcodes (multi, primary).
3. Packaging levels per item.
4. Warehouse topology aggregate (warehouse→zone→aisle→rack→level→location), dock, location types, capacity attributes; `LocationCode` value object + uniqueness.
5. Reason codes catalog with types + deactivation-not-delete rule.
6. Tracking-flag change: normal path (no movements) + controlled endpoint stub guarded by permission + audit (enforcement completed in PHASE-04).
7. Import/export framework (CSV/Excel), background `import_jobs`, per-row validation, export sanitization.
8. Wire permissions + warehouse scope on all endpoints; OpenAPI docs.
9. Tests: CRUD, uniqueness, conversions, tracking-flag, import/export, tenant isolation, authz.
10. Docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Full catalog + topology CRUD live and documented in OpenAPI.
- Barcode/SKU/location uniqueness enforced; UOM conversions resolve correctly.
- Import of a sample catalog file succeeds with per-row error reporting; export produces valid, sanitized CSV/Excel.
- Tracking-flag lifecycle behaves per rule.
- Tenant-isolation + authorization tests green.

## 21. Quality Gate
- [ ] Uniqueness constraints (barcode, SKU, location) enforced at DB + API.
- [ ] UOM conversion validation rejects cyclic/contradictory graphs.
- [ ] Tracking-flag rule implemented (free before movements; controlled after — guard placeholder ready for PHASE-04).
- [ ] Import/export permissioned, validated, injection-safe.
- [ ] Warehouse-scoped authorization on topology writes; tenant isolation proven.
- [ ] Build `-warnaserror` clean; full suite green; OpenAPI updated.

## 22. Definition of Done
All master data needed by the ledger exists with correct precision, uniqueness, UOM conversions, and location addressing; CRUD is permission- and tenant-guarded; import/export works; the tracking-flag lifecycle rule is in place. Ready for PHASE-04.

## 23. Rollback/recovery considerations
Master data changes are reversible via CRUD + audit history; deletions are soft where referenced. Rollback of the phase = revert module + migration (no stock data yet). Re-import from export files supported for recovery.

## 24. Final checklist
- [ ] Items/categories/barcodes/UOM/conversions/packaging modeled + CRUD.
- [ ] Warehouse topology + docks + location types + reason codes modeled + CRUD.
- [ ] Tracking-flag lifecycle rule implemented and tested.
- [ ] Import/export live, validated, injection-safe.
- [ ] Permissions + warehouse scope + tenant isolation enforced.
- [ ] OpenAPI/docs/ADR/CHANGELOG/brain updated.
