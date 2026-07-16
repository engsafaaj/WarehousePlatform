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

## What must not be broken
The domain rules above; the API/security/database rules in [AGENTS.md](../AGENTS.md); one-phase-per-session; no secrets in repo; tests written with code; Quality Gate before advancing.

## Stack (installed, authoritative)
.NET SDK 10.0.301 / C# 14 / ASP.NET Core 10 (in-box OpenAPI 3.1) / EF Core 10 / PostgreSQL 18 / Aspire 13.x (dev only) / OpenTelemetry 1.16 / xUnit v3 + Testcontainers + ArchUnitNET. Clients: WPF, MAUI (Android/iOS/MacCatalyst/Windows), Blazor Web App (BFF). Details: [docs/research/TECH_STACK_VERIFICATION.md](../docs/research/TECH_STACK_VERIFICATION.md).

## Current phase
**PHASE-04 — Inventory Ledger & Stock Balance: COMPLETE (with Docker caveats).** The heart of the system. Immutable append-only `inventory_transactions` (code-level rule + Postgres append-only trigger) and a rebuildable `stock_balances` projection with invariant `on_hand = available + reserved + blocked + quarantined` and non-negative constraints. `MovementEngine` (receipt/issue/move/reserve/release/confirm/block/unblock/quarantine/adjust/reverse) with idempotency keys, optimistic concurrency (row version), negative-stock forbidden by default, lots, serials, FEFO, reservations; reconciliation + full rebuild from the ledger. 11 mandatory ledger tests green. See [ADR-0008](../docs/decisions/ADR-0008-inventory-ledger-implementation.md). Next: **PHASE-05 (Inbound & Putaway)**.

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
xUnit v3 (Microsoft Testing Platform). **74 passed, 3 skipped, 0 failed** (77 total: unit 19, architecture 6, integration 49 + 3 Docker-gated skips). Run tests with `dotnet run --project <test-project>` (solution-level `dotnet test` mis-discovers under MTP).

## Deviations (see STATE.yaml)
Architecture tests use reflection (ArchUnitNET not on NuGet); SQLite is the functional-test DB (no Docker); single DbContext composition (ADR-0006); star UOM model + optional topology depth (ADR-0007); StockKey excludes status (buckets are the decomposition) + engine conflicts surface as 409 (ADR-0008); Aspire AppHost + real-parallel concurrency + DB-trigger immutability + live migration-apply deferred to Docker/CI.

## Top risks
Ledger/balance divergence; concurrency bugs on reservation/picking; idempotency gaps causing double movements; tenant data leakage; scope creep/over-engineering; solo-maintainer bus factor. Full register: [docs/RISKS.md](../docs/RISKS.md).

## Next step
Begin **PHASE-05 — Inbound & Putaway** (only on explicit instruction). See [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md) and [docs/phases/PHASE-05.md](../docs/phases/PHASE-05.md). Inbound documents post to the PHASE-04 `MovementEngine`.
