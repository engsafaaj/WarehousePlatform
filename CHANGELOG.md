# Changelog

All notable changes to WarehousePlatform are recorded here.
Format loosely follows [Keep a Changelog](https://keepachangelog.com/). Dates are UTC.

## [Unreleased]

### PHASE-05 — Inbound & Putaway — 2026-07-16

Receiving and putaway, posting entirely through the movement engine. Build clean (0 warnings); 88 tests pass, 3 Docker-gated skips.

**Added**
- `Inbound` module: `ExpectedReceipt` (+ lines with per-line tolerance), `GoodsReceipt` (+ lines; Draft/Posted/Reversed), `PutawayTask` (suggest-then-confirm).
- `InboundService`: posts every stock change through `MovementEngine`. Receipt posting is atomic (one DB transaction wrapping per-line engine calls) and idempotent (document status + per-line idempotency keys). Reversal reverses Quarantine before Receipt; putaway completion posts a `Move`.
- Receiving: full / partial (accumulates received qty) / blind (no expected doc); per-line tolerance with a distinct elevated `inbound.receive.tolerance.override` permission; lot/serial/expiry capture; inspection routing posts Receipt + Quarantine so stock is Quarantined, not Available.
- Label payloads from receipt lines; rule-based putaway location suggestion (first receivable storage/pick location) + completion move.
- Endpoints `/api/v1/inbound/*`: expected-receipts (list/create/close), receipts (create/get/post/reverse/labels), putaway-tasks (list/suggest-location/complete) — permission-guarded, warehouse-scoped, Idempotency-Key on post/complete.
- Enforced the **tracking-flag lock**: the catalog tracking-flags endpoint returns 409 once the item has any inventory transaction.
- Extended `MovementEngine` reversal to Quarantine/Block/Move. EF migration `Inbound_Putaway` (5 tables). ADR-0009. 7 inbound permissions.

**Fixed**
- `ReverseReceiptAsync` ordered ledger transactions by the string-mapped `MovementType`, sorting "Receipt" before "Quarantine" and reversing a receipt while stock was still quarantined; now ordered explicitly (status shifts first).

**Deviations (see ADR-0009 / STATE.yaml)**
- `InboundService` lives in `Persistence`; ASN deferred (optional; backlog); atomic multi-line posting via an explicit DB transaction; putaway suggestion is a simple pluggable rule.

### PHASE-04 — Inventory Ledger & Stock Balance — 2026-07-16 ⭐

The core of the platform. Build clean (0 warnings); 74 tests pass, 3 Docker-gated skips. All 11 mandatory ledger tests green.

**Added**
- `Inventory` module: immutable `InventoryTransaction` (append-only ledger), `StockBalance` projection (buckets `on_hand/available/reserved/blocked/quarantined` with the invariant and non-negativity), `Lot`, `SerialUnit`, `Reservation`, `IdempotencyRecord`.
- `MovementEngine` (single posting path): receipt, issue, move, reserve, release, confirm, block, unblock, quarantine, release-quarantine, adjust, reverse — appending balanced ledger entries and maintaining the projection atomically. Idempotency keys, optimistic concurrency (row version → 409), negative-stock forbidden by default, lot/serial validation, FEFO selection.
- `InventoryReconciliation`: reconcile the projection against the ledger (drift report) and rebuild it deterministically from the ledger.
- Ledger immutability enforced at two levels: `SaveChanges` blocks update/delete of transactions **and** a PostgreSQL `BEFORE UPDATE OR DELETE` trigger raises.
- Endpoints `/api/v1/inventory/*`: movements (Idempotency-Key header, warehouse-scoped), reservations (create/release/confirm), reverse, balances, ledger, lots, serials, reconcile, rebuild — permission-guarded.
- 7 inventory permissions; EF migration `Inventory_Ledger` (6 tables, StockKey unique index, ledger indexes, `ck_stock_balances_non_negative`, append-only trigger). ADR-0008.
- Mandatory ledger tests (engine-level, SQLite): double idempotent receipt, reserve-last-unit optimistic-concurrency conflict, same-serial confirm conflict + issue-once, FEFO, negative-stock blocked, reverse-posted-document, rebuild == projection, reconcile-detects-drift, lot required, serial single-unit, org isolation, code-level immutability, balance invariant. Docker-gated: real two-parallel-worker reservation race and the DB append-only trigger.

**Fixed**
- `MovementEngine` built ledger entries but never added them to the context — receipts persisted no ledger row; now `AddRange`d before commit.

**Deviations (see ADR-0008 / STATE.yaml)**
- StockKey excludes status (buckets are the decomposition); concurrency conflicts surface as 409 (client/gateway retry is the upgrade path); the engine lives in `Persistence`; `Adjust` is increase-only for now; real-parallel concurrency + DB-trigger immutability + live migration-apply tests are Docker-gated (run on CI).

### PHASE-03 — Catalog & Warehouse Topology — 2026-07-16

Master data for the inventory ledger. Build clean (0 warnings); 60 tests pass, 1 Docker-gated skip.

**Added**
- Modules `Catalog` (Item with tracking flags/attributes/status owning barcodes, UOM conversions, packaging levels; Category tree; UnitOfMeasure; typed ReasonCode) and `Warehouses` (Warehouse, Zone, Location with type/address/capacity, Dock).
- ~30 permission-guarded endpoints: uoms, categories (+cycle-checked update), items (list/get/create + barcodes + tracking-flags + uom-conversions + packaging), reason-codes, warehouses + nested zones/locations/docks (warehouse-scoped writes), CSV imports/exports for items.
- Star UOM conversion model; optional topology depth (aisle/rack/level as location address segments); tracking-flag lifecycle via a dedicated `catalog.item.tracking.change` operation (PHASE-04 adds the "no movements" guard).
- Injection-safe `Csv` helper (sanitizes leading `= + - @`); per-row import validation that reports bad rows without aborting.
- 9 new permissions (catalog.*, warehouse.topology.*) wired into default roles; string-enum JSON on the API.
- EF migration `Catalog_WarehouseTopology` (11 snake_case tables) with SKU/barcode/location uniqueness and `numeric(18,6)`/`(18,4)` precision.
- ADR-0007 (star UOM model, optional topology depth, tracking-flag lifecycle).

**Fixed**
- Guid-key child entities added via a navigation were misclassified as updates (concurrency 500). All Guid `Id` keys are now `ValueGeneratedNever` (generated in the domain). `GET /items` `page`/`pageSize` made optional.

**Deviations (see ADR-0007 / STATE.yaml)**
- Star UOM model (no arbitrary conversion graph); topology depth optional; CSV import synchronous (async jobs + Excel deferred); some CRUD niceties deferred (item PATCH/DELETE, category delete rules, warehouse PATCH).

### PHASE-02 — Identity, Organizations & Security Foundation — 2026-07-16

Secured, multi-tenant platform. Build clean (0 warnings); 41 tests pass, 1 Docker-gated skip.

**Added**
- Modules `IdentityAccess` (User, Role, Permission, RolePermission, UserRole, UserWarehouseAccess, ServiceClient), `Organizations` (Organization), `Audit` (AuditLogEntry); shared `BuildingBlocks.Application` and `BuildingBlocks.Web`; and `WarehousePlatform.Persistence` (`WarehouseDbContext`).
- JWT resource-server authentication (issuer/audience/signature/expiry validated, `alg=none` rejected; OIDC-configurable via `Jwt:Authority`/`Jwt:Audience`).
- Permission-based authorization with a dynamic `perm:<permission>` policy provider; platform-admin bypass; warehouse-scoped access; a fallback policy so every endpoint is guarded or explicitly anonymous.
- Central tenant isolation: EF global query filter on `OrganizationId` for every `ITenantOwned` entity, from the token-derived `ITenantContext`.
- Immutable, insert-only `audit_log` written in the same transaction as the change it records.
- Security headers, per-principal fixed-window rate limiting (429 + `Retry-After`), Problem Details (RFC 9457) with correlation id + machine-readable code, correlation-id middleware.
- Endpoints: `/me`, `/permissions`, `/audit`, `/organizations`, `/users` (+ role assignment, + warehouse-access), `/roles`, `/service-clients`, `/warehouses/{id}/access-check`.
- EF migration `Security_IdentityOrganizationsAudit` (9 snake_case tables); idempotent permission-catalog seeding; per-organization default system roles.
- ADR-0006 (tenancy scoping, single-DbContext composition, flat permission model, audit immutability).
- Security test suite: authn hardening, function-level authz (403), warehouse scope, tenant isolation + forged-id rejection, mass-assignment protection, audit written + immutable, rate limiting (429), endpoint-authz + tenant-ownership conventions, security headers.

**Changed / Removed**
- Retired the PHASE-01 throwaway `PlatformDbContext`/`platform_meta` and its migration; consolidated into `WarehouseDbContext`.
- Pinned `Microsoft.OpenApi` 2.11.0 and `SQLitePCLRaw.lib.e_sqlite3` 2.1.12 to clear NU1903 advisories.
- `.editorconfig`: disabled CA1711 and CA1848 (in addition to CA1716).

**Deviations (see ADR-0006 / KNOWN_ISSUES.md)**
- Single `WarehouseDbContext` composition (not context-per-module). Functional tests use SQLite in-memory (no Docker) with a SQLite-only `DateTimeOffset` ordering converter. Live migration-apply test skipped locally (runs on CI). Direct per-user permission grants, service-client secret rotation, user PATCH, and org GET/PATCH deferred.

### PHASE-01 — Solution Bootstrap — 2026-07-16

Compiling, runnable, tested skeleton. Build clean (0 warnings); 18 tests pass, 1 Docker-gated skip.

**Added**
- Solution `WarehousePlatform.slnx` with 10 projects: `BuildingBlocks.Domain` (Entity, AggregateRoot, ValueObject, Result/Error, IClock, Money, Quantity), `BuildingBlocks.Infrastructure` (PlatformDbContext, PlatformMeta baseline, UtcClock, design-time factory, baseline migration), `ServiceDefaults` (OpenTelemetry), `Api` (ASP.NET Core 10), the reference `Modules.Inventory` (Domain + Contracts), and 3 test projects.
- API endpoints: `GET /api/v1/ping`, `GET /health/live`, `GET /health/ready`, `GET /openapi/v1.json` (in-box OpenAPI 3.1). ProblemDetails + correlation-id middleware.
- EF Core 10 + Npgsql baseline migration `platform_meta` (snake_case, `timestamptz`); idempotent SQL script verified.
- xUnit v3 (Microsoft Testing Platform) tests: unit (Money/Quantity/UtcClock), reflection-based architecture (Domain purity, no generic repository), integration (WebApplicationFactory smoke + Testcontainers migration).
- CI at `.github/workflows/ci.yml`; finalized Central Package Management and analyzer/warnings-as-errors policy.

**Changed**
- Pinned `Microsoft.OpenApi` to 2.11.0 to resolve NU1903 (vulnerable transitive 2.0.0).
- `.editorconfig`: disabled CA1716; relaxed CA1707/CA1859/xUnit1051 for tests; marked EF Migrations as generated code.

**Deviations (see KNOWN_ISSUES.md)**
- Architecture tests use reflection instead of ArchUnitNET (not published on NuGet under that id).
- Aspire AppHost deferred and the live migration-apply test skipped locally — both require Docker (absent here; present on CI).
- Only the reference Inventory module was created; the other 14 modules are added per their phase.

### PHASE-00 — Discovery, Research & Project Brain — 2026-07-16

Planning-only session. No business functionality, no runnable application code yet.

**Added**
- Project brain: `AGENTS.md`, `.agent/` memory files (BRAIN, STATE, CURRENT_PHASE, NEXT_ACTIONS, SESSION_LOG, HANDOFF).
- Research: `docs/research/` — WMS requirements research, competitor analysis (Odoo, Zoho, Dynamics 365 WM, SAP EWM, Oracle WM, inFlow), tech-stack verification (pinned to installed .NET 10.0.301 LTS).
- Planning docs: charter, product vision, requirements catalog, scope matrix, bilingual AR/EN domain glossary, domain model, architecture, data architecture, API guidelines, security model, permissions matrix, observability, test strategy, DevOps/deployment, quality gates, traceability matrix, risks, assumptions, known issues, dependencies, backlog.
- ADRs: ADR-0001 architecture style (Modular Monolith + Clean/Hexagonal), ADR-0002 database (PostgreSQL 18 primary), ADR-0003 authentication (external OIDC + JWT resource server), ADR-0004 inventory ledger (immutable append-only), ADR-0005 API versioning (URL /api/v1).
- Phase plans `docs/phases/PHASE-00.md` … `PHASE-13.md`.
- Session prompts `docs/prompts/` (Arabic session-start + session-end checklist, plus execution/review/security/bug-fix prompts).
- Root config scaffold: `Directory.Build.props`, `Directory.Packages.props` (Central Package Management), `.editorconfig`.

**Notes**
- Stack pinned to the machine's installed toolchain: .NET SDK 10.0.301, EF Core 10, MAUI workloads (Android/iOS/MacCatalyst/Windows). No upgrade required.
- No build or test run this session — no code exists yet. First runnable build lands in PHASE-01.
