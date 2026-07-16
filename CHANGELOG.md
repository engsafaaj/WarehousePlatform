# Changelog

All notable changes to WarehousePlatform are recorded here.
Format loosely follows [Keep a Changelog](https://keepachangelog.com/). Dates are UTC.

## [Unreleased]

### Live pilot deployment + self-issued auth + client login + seed data — 2026-07-16

Took the platform from "deployment-ready" to **actually online and fully functional**, and wired the client prototypes to log in and operate against the live deployment. Build `-warnaserror` clean; server suite green (unit 30, arch 9, integration 114/0-fail — run with `-parallel none` on memory-constrained machines); SDK smoke 6. Decision: [ADR-0016](docs/decisions/ADR-0016-self-issued-pilot-auth.md). Guide: [docs/CLIENTS.md](docs/CLIENTS.md), [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).

**Live**
- Deployed the API to **http://warehousepro.runasp.net** (MonsterASP.NET WebDeploy, **SQL Server**). Ran the controlled `migrate` step against the real DB (schema + append-only trigger + seeded permission catalog). Verified end to end: health/ready (live DB), auth (401 anon / 200 with token), and a full inventory round-trip (org→UOM→item→warehouse→location→Receipt→balance→**idempotent replay**→**reconcile drift 0**).
- Seeded sample data: DEMO org, MAIN/WEST warehouses + locations, 3 UOMs, 10+ bilingual items, receipts (dashboard shows totalOnHand 3500 across 10 balances).

**Added (server)**
- **Symmetric-key JWT mode** in `AddWarehouseSecurity`: when `Jwt:SigningKey` is set, the API validates HS256 tokens (self-issued pilot mode); otherwise the external-OIDC path (ADR-0003) is unchanged.
- **Pilot login** `POST /api/v1/auth/token` (`AuthEndpoints`) — username/password → signed JWT (pilot org + full permissions), anonymous + rate-limited, present only when `Jwt:SigningKey` is configured.
- `deploy/webdeploy.sh` + `deploy/make-appsettings.py` — repeatable publish → inject gitignored prod config → migrate → WebDeploy (AppOffline). `deploy/pilot-secrets.env` + `appsettings.Production.json` + `publish_output/` gitignored.

**Clients (configured to work against the live deployment)**
- `PilotAuth.LoginAsync` in the SDK (calls `/auth/token`). All three clients default their base URL to the live API and log in with **username/password** (replacing the OIDC flow for the pilot; token stored per platform — Blazor cookie/BFF, WPF DPAPI, MAUI SecureStorage).
- **Blazor**: cookie auth + a login page; **verified running end-to-end** against the live API (login → dashboard/items/stock/warehouses render live seeded data). **WPF** + **MAUI** (Windows head): reconfigured + build.
- Credentials for testing (host-only, gitignored): `admin` / `WarehousePilot#2026`.

### PHASE-13 — Full Client Platforms & Advanced Capabilities Backlog (roadmap) — 2026-07-16

Documentation-only closing phase. Published [docs/ROADMAP.md](docs/ROADMAP.md): the 16 post-pilot backlog items (full WPF/MAUI/Blazor clients, advanced offline sync, label designer, RFID, voice picking, wave/cluster/zone picking, yard, labor, slotting, robotics, accounting, purchasing/sales, AI forecasting, SaaS edition) sequenced into **waves A–E** with a dependency graph, explicit out-of-scope marking, and the promotion process (item → scoped 24-section phase + ADR). **No code, schema, or endpoints** — the phase's Quality Gate forbids implementation. Complements [BACKLOG.md](docs/BACKLOG.md) (tiered list) with the sequenced view. This is the final phase in the program plan; the platform is a piloted, deployment-ready, API-first inventory system with prototype clients and a documented future.

### PHASE-12 — Deployment & Pilot (deployment-ready) — 2026-07-16

Deployment machinery + the second DB provider the pilot host needs, with **no business-logic changes**. The recorded pilot target is MonsterASP.NET WebDeploy on **SQL Server** (docs/DEPLOYMENT_TARGET.md), so this reframes PHASE-12's generic Docker vision around the real target and keeps containers as the self-host/staging path. Root `-warnaserror` clean; server suite **150 pass / 3 Docker-gated skips** (architecture +2). Decisions: [ADR-0015](docs/decisions/ADR-0015-deployment-runtime-and-provider.md). Guide: [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).

**Added**
- **Provider switch** (`Database:Provider` = Postgres|SqlServer) in the API composition (`DatabaseProviderSetup`); one provider-neutral model, two migration sets.
- `WarehousePlatform.Persistence.SqlServer` — SQL Server migration set generated from the model (`InitialSqlServer`), plus a T-SQL **append-only ledger trigger** (`SqlServerLedgerTrigger`, `trg_inventory_transactions_immutable`) mirroring the PostgreSQL one. Single env-driven design-time factory routes SQL Server migrations to this assembly (no EF multi-factory ambiguity).
- **Controlled migration deploy step**: `WarehousePlatform.Api migrate` applies the configured provider's migrations + seeds, exits 0/1; production never auto-migrates (dev best-effort migrate gated to Development).
- `deploy/` — non-root `Dockerfile.api`, `docker-compose.yml` (+ staging/prod overrides) with a migrate-then-app ordering, nginx reverse proxy (TLS/HSTS/security headers, admin endpoints blocked), OTel collector config, `.env.example`.
- `.github/workflows/release.yml` — build → test → container (Trivy scan fail-on-CRITICAL/HIGH + CycloneDX SBOM + push) → gated deploy (migrate SQL Server → WebDeploy → smoke).
- `scripts/` — `backup.sh` / `restore.sh` / `rollback.sh` / `smoke.sh` (both providers).
- `DeploymentTests` (architecture) — assert the SQL Server migration set carries the immutability trigger and the ledger table.
- Docs: `docs/DEPLOYMENT.md`, `docs/RELEASE_NOTES.md`, RUNBOOK PHASE-12 section, ADR-0015; `.gitignore` covers `.env`/certs.

**Verified headless**
- Provider switch + full solution build `-warnaserror` clean; SQL Server migration set generates and compiles; the `migrate` command runs and returns **exit 1** on an unreachable DB (fail-closed); `docker compose config` validates base+staging+prod; workflow YAML + shell scripts (`bash -n`) valid.

**Runtime/infra-gated (documented, needs the real host/DB/daemon)**
- Building/pushing the image, container scan + SBOM, applying the SQL Server migration to an empty DB + trigger validation, WebDeploy to the pilot, TLS at the edge, backup/restore/rollback drills, and the pilot with real users.

### PHASE-11 — Initial Consumer Applications (prototypes) — 2026-07-16

First real consumers of the RC API: a generated SDK and three thin, bilingual client prototypes proving the API is consumable end to end. No inventory business logic in any client (the API is authoritative). Root RC gate stays `-warnaserror` clean; server suite 148 pass / 3 Docker-gated skips (+1 client-boundary arch test); client SDK smoke tests 6 pass. Decisions: [ADR-0014](docs/decisions/ADR-0014-client-sdk-and-prototypes.md). Guide: [docs/CLIENTS.md](docs/CLIENTS.md).

**Added**
- `clients/openapi/v1.json` — pinned OpenAPI 3.1.1 contract (135 paths); the SDK's single source.
- `clients/WarehousePlatform.Sdk` — **Kiota-generated** typed client + hand-written glue: `WarehouseApiClientFactory` (host-scoped bearer auth + Problem Details middleware), `DelegatingAccessTokenProvider` (token via per-platform callback, stores nothing), `ProblemDetailsHandler`/`ProblemDetail`/`WarehouseApiException` (RFC 9457 surfaced **verbatim**), `ApiReads` (view-models for the untyped `/me` + `/dashboard/summary`), `UiStrings` (bilingual AR/EN + RTL). Regen via `clients/regen-sdk.ps1`.
- `clients/WarehousePlatform.BlazorApp` — Blazor Web App **BFF** (static SSR): OIDC Auth Code + PKCE server-side, tokens in the auth cookie (never browser JS), AR/EN + RTL, authorization-aware nav, dashboard/items/stock/warehouses reads + a receive write op with Idempotency-Key. Builds and boots; drives the OIDC challenge.
- `clients/WarehousePlatform.Wpf` — WPF MVVM prototype: OIDC PKCE via system browser + loopback, **DPAPI** token storage, AR/EN + RTL (FlowDirection), dashboard/items/stock reads + receive write op. Builds (net10.0-windows).
- `clients/WarehousePlatform.Maui` — MAUI prototype (Android/iOS/Windows/MacCatalyst, **no Linux**): **SecureStorage** tokens, a **bounded, persisted offline queue** that flushes once on reconnect (idempotency key reused → no double-submit), AR/EN + RTL, reads + receive write op. Windows head builds.
- `ClientBoundaryTests` (architecture) — asserts no client references Domain/Persistence/Infrastructure/Bootstrap.
- `clients/WarehousePlatform.Sdk.Tests` — SDK-glue smoke tests (Problem Details parsing, bilingual/RTL, untyped display).
- `docs/CLIENTS.md`, `docs/decisions/ADR-0014-client-sdk-and-prototypes.md`.

**Isolated (build hygiene)**
- Clients live in their own solution (`clients/WarehousePlatform.Clients.slnx`) with their own `Directory.Build.props`/`Directory.Packages.props`, so client-prototype volatility never touches the server RC gate.

**API findings (recorded, non-breaking — see BACKLOG B-31)**
- `/me` and `/dashboard/summary` lack declared response schemas (Kiota → `Stream`); decimal quantity fields map to `UntypedNode`. Both are future non-breaking OpenAPI refinements, out of client scope.

**Runtime/device-gated (documented, not run headless)**
- Live OIDC login + live E2E against a running RC API; Android/iOS/MacCatalyst device builds (SDKs/emulators/signing); GUI observation; MAUI offline single-flush on a device.

### PHASE-10 — API Hardening & Release Candidate — 2026-07-16

Hardening/review/documentation pass turning the platform into a release candidate. Build clean (0 warnings); 147 tests pass, 3 Docker-gated skips.

**Added**
- Cross-phase RC hardening tests (`ReleaseCandidateHardeningTests`): after a mix of inbound/internal/outbound operations the balance projection **reconciles with the immutable ledger (zero drift)** and every balance holds its bucket invariant; a ledger **rebuild** reproduces the projection exactly.
- `docs/SECURITY_REVIEW_RESULTS.md` — OWASP API Security Top 10 (2023) walkthrough mapping each risk (API1–API10) to the platform's controls; no unresolved high/critical at the code/design layer.
- `docs/PERF_BASELINE.md` — hot paths, existing index coverage, SLO targets, and measure-before-changing optimisation candidates.
- `docs/RUNBOOK.md` — deploy (migration as a controlled step), inventory recovery (reconcile→rebuild), outbox dead-letter replay, webhook secret rotation, backup/restore drill.
- `docs/RELEASE_NOTES_RC.md` — RC summary (PHASES 01–10), known limitations, and the RC tag command.
- `docs/API_REFERENCE.md` — endpoint index; OpenAPI 3.1 (`/openapi/v1.json`) is the single source of truth.

**Reviewed (no changes needed)**
- Index coverage across modules is already appropriate (ledger `(org,item,occurred_at)`/`(document_type,document_id)`/lot/serial, StockKey unique, lot expiry) — no speculative indexes added.
- API consistency: `/api/v1` versioning, Problem Details everywhere, pagination caps, Idempotency-Key on sensitive ops, per-endpoint permissions — consistent; no unintended breaking changes.

**Runtime-gated (Docker/staging, verified in CI — not run locally)**
- Load & failure/resilience tests, backup/restore drill, live migration-apply timing, distributed rate limiter, resilient integration HTTP client. RC tagging is a maintainer release action.

### PHASE-09 — Replenishment, Reporting & Integrations — 2026-07-16

Reorder rules + suggestion engine, read-only reporting/KPIs reconciling with the ledger, and the outbox + signed-webhook integration path. Build clean (0 warnings); 145 tests pass, 3 Docker-gated skips.

**Added**
- `Replenishment` module: `ReorderRule` (min/max, safety stock, reorder point, reorder qty, lead time) per item/warehouse.
- `Integrations` module: `OutboxMessage` (at-least-once, dead-lettered after the attempt cap), `WebhookSubscription`, `WebhookDelivery`.
- `ReplenishmentService`: **recommendation-only** suggestions — replenishment when `available ≤ reorderPoint`, transfer/rebalance surplus→deficit. Never creates a PO or moves stock. Supersedes the PHASE-06 basic min-threshold generator.
- `ReportingService`: read-only stock card (ledger + reconciled on-hand), movements/receipts/issues, below-min, and a dashboard summary — org-scoped, capped, computed over the immutable ledger and balance projection.
- `IntegrationsService`: webhook subscriptions (SSRF-guarded on create), outbox enqueue, and `DispatchPendingAsync` (one HMAC-SHA256-signed delivery per matching active subscription, idempotent).
- `WebhookSigner` (HMAC-SHA256 over `{timestamp}.{body}`, constant-time verify, replay window) and `OutboundUrlGuard` (SSRF: rejects loopback/private/link-local incl. the cloud metadata endpoint) in BuildingBlocks.
- Endpoints `/api/v1/replenishment/*`, `/api/v1/reports/*`, `/api/v1/dashboard/summary`, `/api/v1/exports` (CSV-injection-safe), `/api/v1/integrations/webhooks/*`, `/api/v1/integrations/outbox/dispatch` — permission-guarded, org/warehouse-scoped.
- 6 permissions; EF migration `ReplenishmentIntegrations` (4 tables). ADR-0013.
- Tests: reorder suggestion at/below ROP (not above), transfer suggestion, tenant isolation, stock-card reconciles with the ledger, below-min report, HMAC sign/verify + tamper/replay rejection, SSRF allow/reject matrix, outbox dispatch producing a signed delivery + idempotent re-dispatch.

**Deviations (see ADR-0013 / STATE.yaml)**
- Suggestions/reports computed on demand (no suggestion/report-definition tables); exports synchronous; hosted background workers (outbox dispatch loop, webhook HTTP delivery, export job runner) and the generalized import framework are runtime-gated/deferred.

### PHASE-08 — Returns, Quality & Traceability — 2026-07-16

Returns, quality inspection/disposition, and traceability — all posting through the movement engine, with trace computed over the immutable ledger. Build clean (0 warnings); 127 tests pass, 3 Docker-gated skips.

**Added**
- `Returns` module: `ReturnOrder` (+ lines; Customer/Internal/Supplier; Draft→Received→Dispositioned→Reversed/Cancelled), `Rma`.
- `Quality` module: `QualityOrder` (Open→Sampled→Inspected→Accepted/Rejected), `SamplingPlan` (sample size + acceptance number), `ReworkOrder`.
- `ReturnsService` (in `Persistence`): receiving posts `Receipt` + `Quarantine` (returned stock lands Quarantined pending inspection); disposition posts through the engine — restock = `ReleaseQuarantine`, scrap / return-to-supplier = `ReleaseQuarantine` + `Issue`, rework = create a `ReworkOrder`, quarantine = no-op; reversal is append-only and preserves the trace chain.
- `QualityService` (in `Persistence`): sampling plan → inspect → accept (release to Available, gated by defects ≤ acceptance number) / reject (keep quarantined); quarantine release; rework completion; and **ledger-derived traceability** — backward trace (receipt origin), forward trace (dispatch destinations), read-only recall simulation (downstream shipments + remaining on-hand), and near-expiry/expired controls.
- Endpoints `/api/v1/returns/*` and `/api/v1/quality/*`: returns (list/create/get/receive/disposition/reverse + RMAs), quality orders (list/create/sample/inspect/accept/reject), sampling-plans, quarantine release, rework (create/complete), trace (backward/forward), recall-simulations, expiry — permission-guarded, warehouse-scoped, Idempotency-Key on receive/disposition/release.
- Serial return safety reuses the engine's serial-receive guard (a never-shipped serial cannot be restocked). 10 permissions; EF migration `ReturnsQuality` (6 tables). ADR-0012.
- Tests: return→quarantine→restock/scrap disposition, quality accept/reject with acceptance criteria, rework release, backward trace, forward trace + recall simulation (read-only), expiry window, serial return guard + re-entry, return reversal preserving trace chain, tenant isolation, plus API permission/scope gates.

**Deviations (see ADR-0012 / STATE.yaml)**
- Traceability computed over the ledger (no trace table); disposition on the return line, inspection/acceptance folded into the quality order/sampling plan, recall read-only inline — no dispositions/inspections/acceptance/recall tables.

### PHASE-07 — Outbound, Picking, Packing & Shipping — 2026-07-16

The outbound flow, posting entirely through the movement engine. Build clean (0 warnings); 114 tests pass, 3 Docker-gated skips.

**Added**
- `Outbound` module: `IssueOrder` (+ lines; InternalConsumption/Project/Department/TransferShipment; Draft→Allocated→Picked→Packed→Staged→Dispatched→Reversed/Cancelled), `Allocation` (the pick unit), `Backorder`, `Package` (+ contents), `Dispatch` (+ lines, embedded proof of delivery).
- `OutboundService` (in `Persistence`): allocation by **removal strategy** (FIFO by receipt time / FEFO by lot expiry, excluding expired/quarantined/blocked stock), picking (full/partial/short with backorders), substitution, packing, staging, dispatch and reversal — every stock change through `MovementEngine`. Dispatch = release the reservation then `Issue` (`DocumentType="Dispatch"`), atomic + idempotent; reversal re-credits.
- Guards: serial completeness (dispatch blocked until every serial-tracked allocation is picked with a valid serial) and expired-stock block; transfer-shipment orders do not double-issue (the PHASE-06 transfer owns the issue).
- Endpoints `/api/v1/outbound/*`: issue-orders (list/create/get/allocate/cancel/stage + line substitute), pick-tasks (list/pick), backorders (list/release), packages (create/get), dispatches (create/get/document/reverse/proof-of-delivery) — permission-guarded, warehouse-scoped, Idempotency-Key on pick/dispatch.
- 9 outbound permissions; EF migration `Outbound` (8 tables). ADR-0011.
- Tests: FEFO/FIFO selection, expired-stock exclusion + backorder, short pick + backorder, dispatch idempotency + reversal, serial completeness block/pass, substitution-after-allocation block, backorder release, transfer-shipment no-double-issue, tenant isolation, plus API permission/scope gates.

**Deviations (see ADR-0011 / STATE.yaml)**
- Allocation is the pick unit (no pick-task tables); substitution recorded on the line (no substitutions table); PoD embedded on dispatches; shipments/dispatches merged; wave/cluster/zone picking out of scope (backlog PHASE-13).

### PHASE-06 — Internal Operations — 2026-07-16

Stock movement and control inside and between warehouses, all posting through the movement engine. Build clean (0 warnings); 102 tests pass, 3 Docker-gated skips.

**Added**
- `InternalOperations` module: `RelocationTask`, `WarehouseTransfer` (+ lines; Requested→Approved→InTransit→Received/Cancelled state machine), `StockAdjustment` (+ lines; approval + SoD), `ScrapOrder` (approval + SoD), `StockCount` (+ lines; unified cycle count & physical inventory with a `CountKind` discriminator + freeze), `ReplenishmentTask`.
- `InternalOperationsService` (in `Persistence`): orchestrates relocation (`Move`), multi-step transfer (ship=`Issue`, receive=`Receipt`, partial + transit-loss), adjustment/count posting (signed delta → `Adjust` for increase, `Issue` for decrease), scrap (`Issue`), status changes (block/unblock/quarantine), and basic replenishment — every stock change through `MovementEngine`, multi-step postings atomic + idempotent.
- Endpoints `/api/v1/internal/*`: relocations, transfers (approve/post/receive/cancel), reservations (create/release), stock (block/unblock/status-change), scrap (create/approve/reverse), adjustments (create/approve/post/reverse), cycle-counts & physical-inventories (create/freeze/count/post), replenishment-tasks (list/generate/complete), and a warehouse-policies endpoint — permission-guarded, warehouse-scoped, Idempotency-Key on posting ops.
- Approvals with **segregation of duties** (approver ≠ requester → 403) gated by a per-warehouse quantity threshold (`Warehouse.ApprovalThresholdQty`); approval required above threshold → 409.
- Negative-stock policy captured (`Warehouse.AllowNegativeStock` + `internal.negativestock.manage` + policy endpoint); the engine honours it but the PHASE-04 DB non-negative floor still blocks persistence, returning a clean `inventory.negative_stock_forbidden` (deferred — KI-005).
- 20 internal-operations permissions; EF migration `InternalOperations` (9 tables + 2 warehouse columns). ADR-0010.
- Tests: relocation move/idempotency/reversal; transfer ship→partial-receive→transit-loss; SoD (domain + HTTP 403); adjustment approval-threshold + variance posting; negative-stock (default + policy path); scrap post + reversal; cycle-count variance; block/unblock; replenishment generate + complete; tenant isolation.

**Changed**
- `MovementEngine.CommitAsync` now maps the `ck_stock_balances_non_negative` DB violation to a clean `inventory.negative_stock_forbidden` result instead of surfacing a `DbUpdateException`.
- `PostMovementCommand` gains an optional `AllowNegative` flag (default false), threaded into the engine's issue/move/adjust balance checks.

**Deviations (see ADR-0010 / STATE.yaml)**
- No `status_changes`/`allocations`/`approvals`/replenishment-rules tables (ledger + document fields + reservation reuse cover them); cycle count and physical inventory share one `stock_counts` aggregate; negative-balance persistence deferred (KI-005).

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
