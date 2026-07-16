# Project Charter — WarehousePlatform

> **Codename:** `WarehousePlatform` (changeable from one central place — see §11).
> **Document status:** Baseline v1.0 — 2026-07-16.
> **Authoritative environment:** The stack physically installed on the build machine is the single source of truth. This charter records intent; if it conflicts with the pinned stack, the pinned stack wins.

---

## 1. Purpose

WarehousePlatform is a professional, **API-First** warehouse and inventory management platform. Its purpose is to give a single organization a reliable, auditable system of record for physical stock — every unit received, moved, reserved, issued, counted, and adjusted — expressed as an **immutable inventory ledger** with a **reconcilable stock-balance projection**. The API is the product; WPF, MAUI, and Blazor clients are thin consumers that never re-implement business rules.

The platform is deliberately built to **run standalone for one organization on day one** and to **evolve into a multi-tenant SaaS** without a rewrite: multi-tenancy is present from the first migration as `OrganizationId` scoping on a shared database, with tenant boundaries made explicit and enforced by tests.

## 2. Business Goals

| # | Goal | How we know it happened |
|---|------|-------------------------|
| G1 | Trustworthy stock truth | Stock balance can be rebuilt from the ledger and reconciles to zero variance in automated checks |
| G2 | Full traceability | Any lot/serial can be traced forward (where did it go) and backward (where did it come from) end-to-end |
| G3 | API as single source of business rules | No inventory rule exists in any client; contract tests prove clients cannot bypass the API |
| G4 | Correctness over features | No negative on-hand by default; posted documents are immutable and corrected only by reversal |
| G5 | Bilingual, operator-ready | All domain terms exist in AR/EN; clients render RTL/LTR correctly |
| G6 | Evolvable, not rewritten | Standalone → multi-tenant SaaS with additive migrations only |
| G7 | Operable | Observability, backup/restore, and from-empty-DB migrations are proven, not assumed |

## 3. Scope at Charter Level

### In scope (v1)
- Organization / legal entity / site / warehouse topology down to bin/location.
- Item master data: items, variants, barcodes, UOM + conversions, packaging levels.
- Stock dimensions: org, warehouse, location, item, lot, serial, status, owner, expiry, handling unit (license plate).
- Immutable inventory ledger + stock-balance projection (rebuildable, reconcilable).
- Inbound/receiving, putaway, internal transfers/moves, outbound/issue, basic picking, packing, shipping.
- Returns, counting (cycle count / full), quality/quarantine dispositions, basic replenishment rules.
- Approvals/workflow on documents, notifications, reporting/KPIs.
- Weighted-average valuation (WA) only in v1.
- Cross-cutting: OIDC/JWT security, Problem Details (RFC 9457), idempotency, optimistic concurrency, audit log, OpenTelemetry.

### Out of scope (v1) — see `SCOPE_MATRIX.md` for tiers and phases
RFID, voice picking, wave/cluster/zone-optimized picking algorithms, route optimization, slotting optimization, labor management, robotics/AS-RS integration, yard management, full accounting/GL, purchasing, sales/CRM, valuation methods beyond WA (FIFO/LIFO/standard costing as valuation), and a commercial multi-company SaaS billing edition. These are Advanced/Future **optional** modules; none is mandatory for a simple warehouse.

## 4. Stakeholders & Roles

This project is executed by **one person wearing every hat**. Roles are listed so responsibilities are explicit, not to imply a team.

| Role | Responsibility held by the single owner |
|------|------------------------------------------|
| Principal Architect | Module boundaries, Clean/Hexagonal enforcement, ADRs |
| Business Analyst | Requirements catalog, scope tiers, glossary, domain model |
| Backend Engineer | .NET 10 modular monolith, EF Core 10 persistence, API contracts |
| Security Engineer | OIDC/JWT resource server, OWASP API Top 10, secrets hygiene |
| Database Engineer | PostgreSQL 18 schema, migrations, ledger/projection integrity |
| QA Engineer | xUnit v3, Testcontainers, ArchUnitNET, reconciliation tests |
| DevOps | Aspire dev orchestration, OpenTelemetry, backup/restore, CI |
| Tech Lead | Sequencing phases 00–13, definition of done, review gate |

**Decision model:** the owner is accountable for all decisions; ADRs are recorded so the reasoning survives context-switching between hats.

## 5. Success Criteria

| ID | Criterion | Target (to verify, not guarantee) |
|----|-----------|-----------------------------------|
| SC1 | Ledger rebuild | Stock balance rebuilt from ledger == live balance, 0 variance |
| SC2 | No negative stock | Attempt to drive on-hand < 0 is rejected with Problem Details |
| SC3 | Immutability | Posted document edit attempt is rejected; only reversal permitted |
| SC4 | Traceability | Forward + backward trace resolves for any lot/serial in test data |
| SC5 | Tenant isolation | Cross-`OrganizationId` read/write is blocked; proven by tests |
| SC6 | API completeness | Every Core requirement has an endpoint + contract test |
| SC7 | Idempotency | Duplicate idempotency key yields one ledger effect |
| SC8 | Concurrency | Concurrent posting on stale version returns 409/optimistic conflict |
| SC9 | Migrations | From empty DB to current schema runs clean in CI |
| SC10 | Bilingual | All glossary terms present AR/EN; clients render RTL/LTR |
| SC11 | Observability | Traces/metrics/logs correlate by correlation ID |
| SC12 | Central naming | Codename change touches one central place (§11) |

## 6. Guiding Constraints (non-negotiable invariants)

1. **The API is the single source of truth for business rules.** Clients (WPF/MAUI/Blazor) never implement inventory rules — no local stock math, no local posting logic.
2. **No secrets in the repository.** Configuration secrets live outside source control; dev uses user-secrets / environment / Aspire config.
3. **`decimal`, never `double`,** for money and quantity. `double` is prohibited for domain amounts.
4. **UTC everywhere at rest.** Timestamps stored in UTC; localization happens at the edge.
5. **No direct negative stock.** On-hand cannot go below zero by default; overrides are explicit, permissioned, and ledgered.
6. **Posted documents are immutable.** Corrections happen by **reversal**, never by editing a posted record.
7. **Ledger is append-only.** The stock balance is a projection of the ledger and must be rebuildable from it.
8. **Domain never references EF Core or ASP.NET.** Persistence and web concerns stay outside the domain (Clean/Hexagonal).
9. **Multi-tenant from day one.** `OrganizationId` scoping on a shared DB; boundaries explicit and tested.
10. **Every list endpoint is paginated.** No unbounded result sets; no N+1 query patterns.

## 7. Pinned Stack (authoritative — do not "upgrade" in docs)

.NET 10 (SDK 10.0.301) / C# 14 / ASP.NET Core 10 (in-box OpenAPI 3.1) / EF Core 10 / Npgsql PostgreSQL 18 primary (SQL Server 2025 optional) / Aspire 13.x dev orchestration / OpenTelemetry 1.16 / external OIDC + JWT resource server (Keycloak dev, OpenIddict if self-issuing, **no Duende**) / xUnit v3 + Testcontainers + ArchUnitNET / Central Package Management. Clients: WPF (Windows), MAUI (Android/iOS/MacCatalyst/Windows — no Linux), Blazor Web App (BFF).

## 8. Pinned Architecture

Modular Monolith + Clean/Hexagonal per module. Modules: IdentityAccess, Organizations, Warehouses, Catalog, Inventory, Inbound, InternalOperations, Outbound, Returns, Quality, Replenishment, Reporting, Integrations, Notifications, Audit. Immutable Inventory Ledger + Stock Balance projection. URL versioning `/api/v1`. Multi-tenant shared DB + `OrganizationId`. Problem Details (RFC 9457), Idempotency keys, Optimistic Concurrency.

## 9. Capability Tiers

**Core / Standard / Advanced / Future / Out-of-scope** — used consistently across all docs. Advanced WMS (wave/cluster/zone picking, route optimization, RFID, voice, slotting, labor management, valuation beyond WA) are Advanced/Future **optional** modules, never mandatory for a simple warehouse. See `SCOPE_MATRIX.md`.

## 10. High-Level Timeline — Phases 00–13

| Phase | Name | Focus |
|-------|------|-------|
| PHASE-00 | Foundation | Solution skeleton, CPM, Aspire, central naming, CI, empty-DB migration |
| PHASE-01 | Identity & Access | OIDC/JWT resource server, roles/permissions, tenant scoping |
| PHASE-02 | Organizations & Topology | Org/entity/site/warehouse/zone/aisle/rack/level/bin/dock/staging |
| PHASE-03 | Catalog & UOM | Items, variants, barcodes, UOM, conversions, packaging levels |
| PHASE-04 | Inventory Core | Stock dimensions, immutable ledger, balance projection, reconcile |
| PHASE-05 | Inbound & Putaway | Expected receipts, receiving, putaway tasks |
| PHASE-06 | Internal Operations | Transfers, moves, removal strategies (FIFO/FEFO), adjustments |
| PHASE-07 | Outbound & Picking | Reservations/allocations, issue orders, pick tasks (basic) |
| PHASE-08 | Packing & Shipping | Packages, shipments, dispatch |
| PHASE-09 | Returns & Quality | Returns, quality orders, quarantine, dispositions |
| PHASE-10 | Counting & Traceability | Cycle/full counts, adjustments, forward/backward trace, recall |
| PHASE-11 | Replenishment & Valuation | Reorder point/safety stock rules, WA valuation |
| PHASE-12 | Approvals, Notifications, Reporting | Workflow states, notifications, KPIs/reports |
| PHASE-13 | Hardening & Evolvability | Perf, observability, backup/restore, SaaS-readiness checks |

## 11. Central Naming Rule

The project codename **`WarehousePlatform`** must be changeable from **one central place**. No hard-coded product name is scattered across code, configuration, or client UIs.

- A single source (e.g. `Directory.Build.props` property `ProductName` / a central `ProductInfo` constant + a localized resource key) supplies the display name.
- Assemblies, root namespaces, and solution folders derive from that central value where technically feasible; where the physical folder/namespace cannot be reasonably renamed post-hoc, the **displayed** product name still resolves from the central source.
- Clients read the product name from the API/config, never from a literal.
- **Acceptance:** changing the central value updates every user-visible occurrence; a grep for the literal codename in UI/business layers returns only the central definition.

## 12. Definition of Done (charter-level gate)

A phase is done when: Core requirements for the phase have endpoints + contract tests; ledger invariants hold under test; ArchUnitNET boundary tests pass; migrations run from empty DB in CI; observability emits correlated traces; docs (this set) are updated; and no secret or `double` domain amount exists in the diff.
