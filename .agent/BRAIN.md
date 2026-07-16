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

## What must not be broken
The domain rules above; the API/security/database rules in [AGENTS.md](../AGENTS.md); one-phase-per-session; no secrets in repo; tests written with code; Quality Gate before advancing.

## Stack (installed, authoritative)
.NET SDK 10.0.301 / C# 14 / ASP.NET Core 10 (in-box OpenAPI 3.1) / EF Core 10 / PostgreSQL 18 / Aspire 13.x (dev only) / OpenTelemetry 1.16 / xUnit v3 + Testcontainers + ArchUnitNET. Clients: WPF, MAUI (Android/iOS/MacCatalyst/Windows), Blazor Web App (BFF). Details: [docs/research/TECH_STACK_VERIFICATION.md](../docs/research/TECH_STACK_VERIFICATION.md).

## Current phase
**PHASE-10 — API Hardening & Release Candidate: COMPLETE (runtime-gated items in CI).** The platform is a hardened RC covering the full loop (01–09). PHASE-09 added reorder rules + recommendation-only suggestions, read-only reporting/KPIs (reconciling with the ledger), and the transactional Outbox + HMAC-signed webhooks + SSRF guard ([ADR-0013](../docs/decisions/ADR-0013-replenishment-reporting-integrations.md)). PHASE-10 added cross-phase reconciliation invariant tests (zero drift + rebuild reproduces the projection), an OWASP API Top 10 review, an index/API-consistency review, and the RC docs ([SECURITY_REVIEW_RESULTS](../docs/SECURITY_REVIEW_RESULTS.md), [PERF_BASELINE](../docs/PERF_BASELINE.md), [RUNBOOK](../docs/RUNBOOK.md), [RELEASE_NOTES_RC](../docs/RELEASE_NOTES_RC.md), [API_REFERENCE](../docs/API_REFERENCE.md)). Load/failure/backup-restore/migration-timing are runtime-gated (Docker/CI). RC ready to tag. Next: **PHASE-11 (Initial Consumer Applications — prototypes only)**.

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
xUnit v3 (Microsoft Testing Platform). **147 passed, 3 skipped, 0 failed** (150 total: unit 30, architecture 6, integration 114 = 111 pass + 3 Docker-gated skips). Run tests with `dotnet run --project <test-project>` (solution-level `dotnet test` mis-discovers under MTP).

## Deviations (see STATE.yaml)
Architecture tests use reflection (ArchUnitNET not on NuGet); SQLite is the functional-test DB (no Docker); single DbContext composition (ADR-0006); star UOM model + optional topology depth (ADR-0007); StockKey excludes status (buckets are the decomposition) + engine conflicts surface as 409 (ADR-0008); internal-ops in-transit is a document state + approvals-on-document + unified counts + no status/allocation/approval tables (ADR-0010); negative-stock override persistence deferred to a DB-floor-relaxation ADR (KI-005); outbound allocation-is-the-pick-unit + substitution-on-line + PoD-on-dispatch + dispatch=release+issue + wave/zone picking out of scope (ADR-0011); returns/quality traceability computed over the ledger + no dispositions/inspections/acceptance/recall tables (ADR-0012); replenishment suggestions + reports computed on demand (no suggestion/read-model tables) + outbox/webhook HTTP-send workers runtime-gated (ADR-0013); Aspire AppHost + real-parallel concurrency + DB-trigger immutability + live migration-apply + load/failure/backup-restore deferred to Docker/CI.

## Top risks
Ledger/balance divergence; concurrency bugs on reservation/picking; idempotency gaps causing double movements; tenant data leakage; scope creep/over-engineering; solo-maintainer bus factor. Full register: [docs/RISKS.md](../docs/RISKS.md).

## Next step
Begin **PHASE-11 — Initial Consumer Applications (prototypes only)** (only on explicit instruction). See [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md) and [docs/phases/PHASE-11.md](../docs/phases/PHASE-11.md). Generate the OpenAPI SDK and prove a thin WPF/MAUI/Blazor client authenticates + performs basic ops against the RC API — **no business logic in the clients**. Needs the client-sdk-generator ADR (Kiota vs NSwag).
