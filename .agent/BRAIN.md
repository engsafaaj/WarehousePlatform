# BRAIN.md — the condensed project mind

Read this first, then [.agent/STATE.yaml](STATE.yaml). Keep it short; link to detail rather than duplicating it.

## Why this system exists
A professional, API-First warehouse & inventory platform. The API is the single source of truth for business rules; WPF/MAUI/Blazor are thin OpenAPI consumers. The goal is a reliable movement ledger with reconcilable balances, full traceability, precise permissions, and repeatable deployment — not CRUD over items and warehouses.

## Architectural boundaries
- **Modular Monolith** + Clean/Hexagonal per module. Domain never references EF Core or ASP.NET Core.
- Modules: IdentityAccess, Organizations, Warehouses, Catalog, Inventory, Inbound, InternalOperations, Outbound, Returns, Quality, Replenishment, Reporting, Integrations, Notifications, Audit.
- No generic repository, no CQRS/MediatR by reflex, no microservices by default. Justify additions in an ADR.

## Most important inventory rules (do not break)
- Immutable, append-only **Inventory Ledger** + reconcilable, rebuildable **Stock Balance** projection. No bare `Quantity`.
- Posted documents are immutable; correct by reversal only.
- `decimal` for qty/money (qty `numeric(18,4)`, cost `numeric(18,6)`). UTC storage.
- No negative stock by default (policy + permission to override).
- Serial unique within scope; lot/serial flag correctable only before movements exist.
- Removal strategy (FIFO/FEFO) is separate from valuation method.
- Idempotency keys + optimistic concurrency on sensitive ops. Never trust client-supplied Org/Warehouse IDs.

## Current decisions (ADRs, all Accepted 2026-07-16)
- 0001 Modular Monolith + Clean/Hexagonal.
- 0002 PostgreSQL 18 primary (Npgsql EF Core 10); SQL Server 2025 optional; provider-neutral EF.
- 0003 External OIDC + ASP.NET Core JWT resource server (Keycloak dev; OpenIddict if self-issuing; **no Duende**). Self-issuing sub-decision pending.
- 0004 Immutable Inventory Ledger + Stock Balance projection. **The critical one.**
- 0005 URL versioning `/api/v1`; OpenAPI 3.1 as contract.
- 0006 Tenancy (shared-DB `OrganizationId` global filter), single `WarehouseDbContext`, flat permission model, immutable audit.
- 0007 Catalog/topology: star UOM model, optional topology depth (location address segments), tracking-flag lifecycle.
- 0008 Inventory ledger implementation: immutability (code + DB trigger), StockKey/buckets, idempotency, optimistic concurrency, negative-stock forbidden, FEFO, reconcile/rebuild.
- 0009 Inbound: per-line tolerance + override permission, blind receiving, atomic idempotent posting via the engine, quarantine routing, rule-based putaway suggestion.
- 0010 Internal ops: transfer document state machine (in-transit = shipped−received, not a bucket), approvals embedded on docs + SoD, cycle/physical counts unified, signed adjustment splits to Adjust/Issue, negative-stock policy captured but DB-floor persistence deferred (KI-005).
- 0011 Outbound: removal strategy per line (FIFO by receipt / FEFO by expiry, excl. expired/quarantined) separate from valuation; allocation is the pick unit; dispatch = ReleaseReservation + Issue (uniform reversal, no engine change); serial completeness + expired-stock gates; substitution on the line (permission + active-item policy); transfer-shipment orders don't double-issue.
- 0012 Returns/Quality: return receive = Receipt + Quarantine; disposition via engine (restock=ReleaseQuarantine, scrap/RTS=+Issue, rework=ReworkOrder); quality accept gated by defects ≤ acceptance; **traceability computed over the immutable ledger** (no trace table); reversal append-only preserves the trace chain; serial return guard reuses the engine.
- 0013 Replenishment/Reporting/Integrations: suggestions are recommendation-only (computed, no tables); reports read-only over the ledger (reconcile-tested, no read-model yet); transactional **Outbox** + HMAC-signed webhooks + SSRF guard; hosted delivery workers runtime-gated.
- 0014 Client SDK + prototypes: **Kiota**-generated SDK (over NSwag) from the pinned OpenAPI 3.1.1 contract; three **thin** prototypes (Blazor BFF / WPF DPAPI / MAUI SecureStorage), Auth Code+PKCE, token storage per platform; clients isolated from the server RC gate; no business logic in clients.
- 0015 Deployment runtime + provider: pilot target = **MonsterASP.NET WebDeploy + SQL Server** (containers = self-host/staging path); config-driven **provider switch** (Postgres|SqlServer), one provider-neutral model + two migration sets; append-only ledger trigger re-expressed as T-SQL; migrations are a **controlled `migrate` step** (never auto-run in prod); Aspire dev-only.

## What must not be broken
The domain rules above; the API/security/database rules in [AGENTS.md](../AGENTS.md); one-phase-per-session; no secrets in repo; tests written with code; Quality Gate before advancing.

## Stack (installed, authoritative)
.NET SDK 10.0.301 / C# 14 / ASP.NET Core 10 (in-box OpenAPI 3.1) / EF Core 10 / PostgreSQL 18 / Aspire 13.x (dev only) / OpenTelemetry 1.16 / xUnit v3 + Testcontainers + ArchUnitNET. Clients: WPF, MAUI (Android/iOS/MacCatalyst/Windows), Blazor Web App (BFF). Details: [docs/research/TECH_STACK_VERIFICATION.md](../docs/research/TECH_STACK_VERIFICATION.md).

## Current status: LIVE PILOT
**The API is deployed ONLINE and fully functional at http://warehousepro.runasp.net** (MonsterASP.NET WebDeploy, **SQL Server** — migrated with the append-only trigger + seeded permissions). Auth is a **self-issued symmetric-key JWT** mode with a **pilot login** `POST /api/v1/auth/token` (ADR-0016) — no external IdP needed for the pilot. Verified end to end live (health, 401/200 auth, full inventory round-trip with idempotency + reconcile drift 0). Seeded sample data (DEMO org, MAIN/WEST, 10+ items, stock). **All three clients (Blazor/WPF/MAUI) point at the live URL and log in with username/password** (SDK `PilotAuth`); Blazor verified running end-to-end. Credentials + secrets are host-only (gitignored `deploy/pilot-secrets.env`). Redeploy: `bash deploy/webdeploy.sh`. Caveats: `http` only (add TLS before GA); pilot shared-credential + symmetric key are pilot-only — GA returns to OIDC (ADR-0003). Integration suite needs `-parallel none` on this memory-constrained box (passes in CI).

## Prior phase (PHASE-13)
**Full Client Platforms & Advanced Capabilities Backlog: COMPLETE (documentation only).** Published [docs/ROADMAP.md](../docs/ROADMAP.md) — the 16 post-pilot backlog items (full WPF/MAUI/Blazor clients, advanced offline sync, label designer, RFID, voice picking, wave/cluster/zone picking, yard, labor, slotting, robotics, accounting, purchasing/sales, AI forecasting, SaaS edition) sequenced into **waves A–E** with a dependency graph, explicit out-of-scope marking, and the item→scoped-phase promotion process. No code/schema/endpoints. **This is the final phase in the program plan** — all of PHASES 00–13 are complete. What remains is the infra-gated execution of PHASE-11/12 on real infrastructure and promoting roadmap items into new phases.

## Prior phase (PHASE-12)
**Deployment & Pilot: DEPLOYMENT-READY (infra execution is gated).** The recorded pilot target is **MonsterASP.NET WebDeploy + SQL Server** ([DEPLOYMENT_TARGET.md](../docs/DEPLOYMENT_TARGET.md)), so PHASE-12 was built for that (containers kept as the self-host/staging path). Added a config-driven **provider switch** (`Database:Provider` = Postgres|SqlServer) — one provider-neutral model, **two migration sets**; a new `WarehousePlatform.Persistence.SqlServer` assembly holds the SQL Server migrations (generated offline via one env-driven design-time factory) **including a T-SQL append-only ledger trigger** mirroring the Postgres one (arch test guards it). Migrations are a **controlled `WarehousePlatform.Api migrate` step** (exit 0/1, never auto-run in prod). Authored `deploy/` (non-root Dockerfile, compose base+staging+prod with migrate-then-app ordering, nginx TLS/HSTS proxy, OTel collector), `release.yml` CI/CD (build→test→scan+SBOM+push→gated migrate+WebDeploy+smoke), and backup/restore/rollback/smoke scripts. Verified headless: build clean; SQL Server migrations generate+compile; `migrate` exits 1 on an unreachable DB; compose/YAML/scripts valid; server suite 150 pass / 3 skips. Image build/push, scan+SBOM, live SQL Server migrate+trigger, WebDeploy, TLS, backup/restore drills, and the pilot are **infra-gated** ([ADR-0015](../docs/decisions/ADR-0015-deployment-runtime-and-provider.md), [DEPLOYMENT.md](../docs/DEPLOYMENT.md)). Next: run the gated infra steps on the real host, then PHASE-13.

## Prior phase (PHASE-11)
**Initial Consumer Applications (prototypes): COMPLETE (live OIDC/E2E + device builds are runtime/device-gated).** First real consumers of the RC API. Pinned the OpenAPI 3.1.1 contract (`clients/openapi/v1.json`) and generated a shared **Kiota** SDK (`clients/WarehousePlatform.Sdk`) + hand-written glue (host-scoped bearer auth, RFC 9457 surfaced verbatim, bilingual `UiStrings`). Three **thin** prototypes consume it with **no business logic**: **Blazor BFF** (static SSR, OIDC Auth Code+PKCE server-side, tokens in cookie — builds AND boots, drives the OIDC challenge), **WPF** (MVVM, **DPAPI** tokens, PKCE loopback — builds net10.0-windows), **MAUI** (**SecureStorage**, **bounded offline queue** flushing once on reconnect, no Linux — Windows head builds). All bilingual AR/EN + RTL, one write op (inbound receipt) with Idempotency-Key. Clients isolated in their own solution/props so the **server RC gate is untouched** ([ADR-0014](../docs/decisions/ADR-0014-client-sdk-and-prototypes.md), [CLIENTS.md](../docs/CLIENTS.md)). Live OIDC login/E2E and Android/iOS/Mac device builds are runtime/device-gated (headless box lacks the infra). Next: runtime/device validation, then **PHASE-12** (only on explicit instruction).

## PHASE-09/10 foundation (still in force)
Suggestions are **recommendations only** (never auto-PO/move stock), computed on demand. Reports read the immutable ledger + projection and **reconcile with it** (tested). The **Outbox** is the reliable external-eventing mechanism: events written in the domain transaction, dispatched at-least-once with HMAC-SHA256-signed webhook deliveries (`WebhookSigner`), dead-lettered after the attempt cap; outbound URLs pass `OutboundUrlGuard` (SSRF). Hosted delivery/dispatch/export workers are runtime-gated. RC invariant: after any batch, reconciliation drift must be 0 (`ReleaseCandidateHardeningTests`).

## Prior phase (PHASE-08)
**Returns, Quality & Traceability: COMPLETE.** New `Returns` module (ReturnOrder+lines, Rma) and `Quality` module (QualityOrder, SamplingPlan, ReworkOrder) + `ReturnsService`/`QualityService` posting every stock change through the `MovementEngine`. Return receive = Receipt + Quarantine (lands Quarantined); disposition = restock (ReleaseQuarantine) / scrap+RTS (ReleaseQuarantine+Issue) / rework (ReworkOrder) / quarantine (no-op). Quality: sampling plan → inspect → accept (release, gated by defects ≤ acceptance) / reject (stay quarantined); quarantine release; rework completion. **Traceability computed over the immutable ledger** (backward/forward trace, read-only recall sim, near-expiry/expired). Reversal append-only preserves the trace chain; serial return guard reuses the engine. See [ADR-0012](../docs/decisions/ADR-0012-returns-quality-traceability.md). Next: **PHASE-09 (Replenishment, Reporting & Integrations)**.

## PHASE-08 foundation (still in force)
**Traceability is latent in the ledger** — every `InventoryTransaction` carries `DocumentType`/`DocumentId`, lot/serial, from/to, `OccurredAtUtc`, `ReversesTransactionId`. Backward trace = Receipt entries, forward trace = Issue entries, recall = downstream Dispatch issues + remaining on-hand (read-only). No denormalized trace store (read-model deferred). Returns land Quarantined (Receipt+Quarantine); disposition/accept post `ReleaseQuarantine`/`Issue` via the engine. Reversal is append-only (preserves the chain).

## Prior phase (PHASE-07)
**Outbound: COMPLETE.** New `Outbound` module (IssueOrder+lines, Allocation as the pick unit, Backorder, Package+contents, Dispatch+lines with embedded PoD) + `OutboundService` posting every stock change through the `MovementEngine`. Allocation by removal strategy (FIFO by receipt / FEFO by expiry, excluding expired/quarantined/blocked); pick full/partial/short + backorders; substitution (elevated permission + active-item policy, on the line); pack/stage; dispatch = ReleaseReservation + Issue (DocumentType=Dispatch), atomic + idempotent; reversal re-credits. Serial completeness + expired-stock gates before ship; transfer-shipment orders don't double-issue. See [ADR-0011](../docs/decisions/ADR-0011-outbound.md). Next: **PHASE-08 (Returns, Quality & Traceability)**.

## PHASE-07 foundation (still in force)
Outbound posts through the engine: **allocate = Reserve**, **dispatch = ReleaseReservation + Issue** (`DocumentType="Dispatch"`, uniformly reversible). Removal strategy (FIFO/FEFO) is separate from cost valuation and excludes expired/quarantined/blocked stock. The `Allocation` is the pick unit (no pick-task tables). Serial-tracked lines: qty-1 allocations, serial captured at pick, dispatch blocked until every serial is captured. Wave/cluster/zone picking is out of scope (backlog PHASE-13).

## Prior phase (PHASE-06)
**Internal Operations: COMPLETE.** New `InternalOperations` module (RelocationTask, WarehouseTransfer+lines with a Requested→Approved→InTransit→Received state machine, StockAdjustment+lines, ScrapOrder, StockCount+lines unifying cycle count & physical inventory, ReplenishmentTask) + `InternalOperationsService` that posts every stock change through the `MovementEngine`. Relocation (Move), multi-step transfer (ship=Issue, receive=Receipt, partial + transit-loss), reservation/allocation (engine Reserve/Release), block/unblock/status-change, scrap (Issue), adjustment & count posting (signed delta → Adjust for increase / Issue for decrease), approvals with SoD (approver≠requester → 403) gated by a per-warehouse quantity threshold, basic min-threshold replenishment. Negative-stock policy wired but persistence blocked by the PHASE-04 DB floor → clean `inventory.negative_stock_forbidden` (KI-005, deferred). See [ADR-0010](../docs/decisions/ADR-0010-internal-operations.md). Next: **PHASE-07 (Outbound)**.

## PHASE-06 foundation (still in force)
Internal stock ops all post through the `MovementEngine`. In-transit is a transfer-document state (shipped−received), not a stock bucket. Approvals live on the document (RequestedBy/ApprovedBy) with SoD in the domain; approval is required above a per-warehouse `ApprovalThresholdQty`. Cycle count & physical inventory are one `StockCount` aggregate. **The engine's `Adjust` path is increase-only** (positive quantities only) — decreases post as `Issue`. Negative-stock override is captured (`Warehouse.AllowNegativeStock`) but the DB non-negative floor forbids persistence (KI-005).

## PHASE-04 foundation (still in force)
Immutable append-only ledger (code + Postgres trigger) + rebuildable `stock_balances` projection. `MovementEngine` is the single posting path — idempotency, optimistic concurrency (409), negative-stock forbidden, lots/serials/FEFO, reversal. **All later phases (inbound/internal/outbound) post through it; never write balances directly.**

## Ledger rules (do not break)
- The ledger is append-only and the single source of truth; `stock_balances` is a rebuildable projection (never a bare quantity). Correct stock only by appending reversal movements.
- Post all stock changes through `MovementEngine`. Negative available is forbidden by default. Idempotency-Key on every posting; optimistic concurrency (Version) on balances/serials/reservations → conflicts are 409.
- Lot-tracked ⇒ lot required; serial-tracked ⇒ qty 1 and one location/status per serial. StockKey = (org, warehouse, item, location, lot?, serial?); status lives in buckets.

## PHASE-02 foundation (still in force)
JWT auth (alg=none rejected), permission authz (`perm:<x>`), central tenant isolation (EF global filter on every `ITenantOwned`), immutable audit, security headers, rate limiting. Modules: IdentityAccess, Organizations, Audit + BuildingBlocks.Application/Web + Persistence (`WarehouseDbContext`). Any new tenant entity must implement `ITenantOwned` (convention test enforces it). Guid keys are `ValueGeneratedNever` (domain generates them).

## Key rules added this phase (do not break)
- Tenant isolation is central: implement `ITenantOwned` on any tenant entity → it's auto-filtered. Never trust client-supplied org/warehouse ids. See [ADR-0006](../docs/decisions/ADR-0006-tenancy-persistence-audit.md).
- One app `DbContext` (`WarehouseDbContext`) in `WarehousePlatform.Persistence`; domains stay persistence-free.
- Audit log is insert-only (SaveChanges throws on modify/delete). Every business endpoint has an explicit permission policy (fallback policy requires auth).

## Build status
`dotnet build -warnaserror` → succeeded, **0 warnings, 0 errors**.

## Test status
xUnit v3 (Microsoft Testing Platform). Server suite **150 passed, 3 skipped, 0 failed** (153 total: unit 30, architecture 9, integration 114 = 111 pass + 3 Docker-gated skips). Plus client SDK glue smoke tests **6 pass** (`clients/WarehousePlatform.Sdk.Tests`, run from the clients solution). Run tests with `dotnet run --project <test-project>` (solution-level `dotnet test` mis-discovers under MTP).

## Deviations (see STATE.yaml)
Architecture tests use reflection (ArchUnitNET not on NuGet); SQLite is the functional-test DB (no Docker); single DbContext composition (ADR-0006); star UOM model + optional topology depth (ADR-0007); StockKey excludes status (buckets are the decomposition) + engine conflicts surface as 409 (ADR-0008); internal-ops in-transit is a document state + approvals-on-document + unified counts + no status/allocation/approval tables (ADR-0010); negative-stock override persistence deferred to a DB-floor-relaxation ADR (KI-005); outbound allocation-is-the-pick-unit + substitution-on-line + PoD-on-dispatch + dispatch=release+issue + wave/zone picking out of scope (ADR-0011); returns/quality traceability computed over the ledger + no dispositions/inspections/acceptance/recall tables (ADR-0012); replenishment suggestions + reports computed on demand (no suggestion/read-model tables) + outbox/webhook HTTP-send workers runtime-gated (ADR-0013); client prototypes Kiota-generated SDK + thin apps isolated from the RC gate, live OIDC/E2E + Android/iOS/Mac device builds device/runtime-gated (ADR-0014); SQL Server provider switch + second migration set + T-SQL ledger trigger + controlled migrate step for the WebDeploy pilot target, with image build/scan/SBOM/WebDeploy/backup-restore drills/pilot infra-gated (ADR-0015); Aspire AppHost + real-parallel concurrency + DB-trigger immutability + live migration-apply + load/failure/backup-restore deferred to Docker/CI.

## Top risks
Ledger/balance divergence; concurrency bugs on reservation/picking; idempotency gaps causing double movements; tenant data leakage; scope creep/over-engineering; solo-maintainer bus factor. Full register: [docs/RISKS.md](../docs/RISKS.md).

## Next step
**All planned phases (00–13) are complete.** There is no further phase to execute. Future work is (a) the infra-gated execution of PHASE-11/12 on real infrastructure (live OIDC/E2E + device builds; image build/scan/SBOM, SQL Server migrate + trigger validation, WebDeploy, TLS, backup/restore drills, pilot), and (b) **promoting [docs/ROADMAP.md](../docs/ROADMAP.md) backlog items** into new scoped phases — each needs its own 24-section plan + ADR, only on explicit instruction. See [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md).
