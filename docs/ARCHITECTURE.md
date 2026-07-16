# WarehousePlatform — Architecture

> Status: Baseline (living document) · Last updated: 2026-07-16 · Owners: Principal Architecture
> Stack is **pinned** (see [Pinned Stack](#0-pinned-stack)). This doc describes structure and rules, not a roadmap to change the stack.

---

## 0. Pinned Stack

| Concern | Choice | Notes |
|---|---|---|
| Runtime / language | .NET 10 (SDK 10.0.301), C# 14 | LTS baseline |
| Web | ASP.NET Core 10 | In-box OpenAPI 3.1 via `Microsoft.AspNetCore.OpenApi`; `WithOpenApi(...)` is deprecated — use `AddOpenApi()`/`MapOpenApi()` + document transformers |
| ORM | EF Core 10 | Provider-neutral usage only in shared code |
| DB (primary) | PostgreSQL 18 (Npgsql) | Row-level multi-tenant, snake_case |
| DB (secondary, optional) | SQL Server 2025 | Second provider; constrains us to provider-neutral EF |
| Dev orchestration | Aspire 13.x | **Dev-time only**, AppHost is not a prod runtime dependency |
| Telemetry | OpenTelemetry 1.16 | logs + metrics + traces |
| AuthN | External OIDC + ASP.NET Core JWT resource server | Keycloak 26 (dev). OpenIddict (OSS) only if we self-issue, after ADR. **No Duende commercial.** |
| Testing | xUnit v3 + Testcontainers + ArchUnitNET | Arch rules enforce layering |
| Packages | Central Package Management (CPM) | `Directory.Packages.props` |

---

## 1. API-First — the principle and why

**API-First** means the HTTP contract (OpenAPI 3.1) is the primary product artifact. Every capability is exposed through a versioned, documented, testable API **before** any UI consumes it. UIs (WPF, MAUI, Blazor) are *clients* generated from the contract, never privileged insiders.

Why:

| Driver | Consequence |
|---|---|
| Multiple heterogeneous clients (desktop WPF, mobile MAUI, web Blazor, 3rd-party integrators) | One authoritative contract; no client gets a private backdoor |
| Long-lived integrations | Contract stability + explicit versioning + breaking-change policy |
| Test surface | Contract tests + generated SDKs mean clients break at build time, not in production |
| Parallel work | Front-end and back-end teams agree on OpenAPI, then build against it independently |

Rule: **no capability ships without an API surface.** Internal-only helpers that never cross the process boundary are not "capabilities"; they are implementation.

---

## 2. Modular Monolith — rationale

We deploy **one process** (the API host) plus a worker host, not a fleet of microservices. Inside, the code is partitioned into **modules** with hard seams so any module can later be extracted into its own service without a rewrite.

**Why monolith first (vs microservices now):**

| Microservices cost we avoid now | How the modular monolith keeps the option |
|---|---|
| Network hops, partial failure, distributed transactions | In-process calls; single DB transaction where a use case needs atomicity |
| Ops overhead (14 pipelines, 14 dashboards) | One deploy unit, one observability surface |
| Premature boundaries that turn out wrong | Boundaries are code seams (contracts + separate assemblies), cheap to move |
| Data consistency across services | Immutable ledger + outbox already model the eventing we'd need later |

**The seams that make extraction cheap:**

1. Each module is its own set of assemblies (Domain/Application/Infrastructure/Contracts).
2. Modules talk **only** through published *contracts* (DTOs + interfaces in `*.Contracts`), never by referencing another module's Domain/Infrastructure.
3. Cross-module side effects go through **Domain Events (in-module)** and the **Outbox** (for anything that will become a network call).
4. Each module owns its tables (schema-per-module, see DATA_ARCHITECTURE). No cross-module FK.

When a module must scale or fail independently, we swap its in-process contract implementation for an HTTP/gRPC client. Nothing else changes.

---

## 3. Layer model (Clean / Hexagonal per module)

Each module has four layers. Dependencies point **inward** only.

```mermaid
graph TD
    API["API / Contracts<br/>(controllers, DTOs, mappers)"] --> APP["Application<br/>(use cases, ports, policies)"]
    INFRA["Infrastructure<br/>(EF Core, adapters, outbox)"] --> APP
    APP --> DOM["Domain<br/>(entities, value objects, domain events, invariants)"]
    INFRA --> DOM
    style DOM fill:#1b5e20,color:#fff
    style APP fill:#0d47a1,color:#fff
    style INFRA fill:#4a148c,color:#fff
    style API fill:#e65100,color:#fff
```

| Layer | May reference | MUST NOT reference | Contains |
|---|---|---|---|
| **Domain** | Nothing but BCL primitives + other Domain types in same module | EF Core, ASP.NET Core, Npgsql, HTTP, DI containers, other modules | Entities, value objects, aggregates, domain events, invariants, domain services, *ports as interfaces it needs* (e.g. `IStockLedger`) |
| **Application** | Domain (same module); other modules' **Contracts** only | EF Core types, ASP.NET types, concrete adapters | Use cases (application services), input/output DTOs, port interfaces (repositories, clock, id-gen, outbox), authorization policy checks, transaction orchestration |
| **Infrastructure** | Application + Domain (same module) | ASP.NET Core MVC/controllers | EF Core `DbContext`, entity configs, repository implementations, migrations, outbox writer, adapters to external systems, `IHostedService` workers |
| **API** | Application + this module's Contracts | Domain internals of *other* modules, Infrastructure of *any* module directly | Controllers, minimal endpoints (rare), request/response models, model validation, versioning, ProblemDetails mapping, mapping to Application DTOs |

**Hard rules (enforced by ArchUnitNET tests):**

- `*.Domain` has **zero** references to `Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore.*`, `Npgsql`.
- No layer skips: API → Domain directly is forbidden; it goes through Application.
- No module references another module's `*.Domain`, `*.Application`, or `*.Infrastructure`.
- Cross-module call = reference to the *other* module's `*.Contracts` only.

### The "no useless plumbing" rules

- **No empty layers.** A module with no domain logic (e.g. a thin read model) may collapse Application into a couple of query services — don't create ceremony classes to fill a template.
- **No interface with one implementation "for testing".** We test through Testcontainers with the real EF adapter. Introduce a port only when (a) Domain/Application genuinely needs to invert a dependency, or (b) there are ≥2 real implementations. One-impl interfaces require justification in review.
- **No Generic Repository.** No `IRepository<T>` hiding EF Core. We use `DbContext`/`DbSet` directly inside Infrastructure query code, and expose **specialized repositories only where a domain concept exists** (e.g. `IInventoryLedger.Append(...)`, `IReceiptRepository.GetForPosting(id)`). A repository method must carry domain meaning, not `GetById/Add/Save` boilerplate.
- **No CQRS/MediatR/Event Bus by default.** Use cases are plain classes invoked directly by controllers. Any of these patterns requires an ADR justifying the specific pain it solves.

---

## 4. Modules

15 modules. Each is a bounded context owning its tables and its contracts.

| Module | Responsibility (one paragraph) |
|---|---|
| **IdentityAccess** | Maps external OIDC identities to platform users, resolves the user's roles/permissions and org/warehouse scope claims, and answers authorization questions for other modules. It does not issue tokens (external IdP does); it owns user↔role↔permission↔scope assignments and the permission catalog. |
| **Organizations** | Tenancy root. Owns Organization entities, org-level settings (time zone, currency, number formats), and the org lifecycle (create, suspend). Every other module's data is scoped by `OrganizationId` sourced here. |
| **Warehouses** | Physical/logical warehouse topology: warehouses, zones, aisles, locations/bins, and location attributes (pickable, bulk, quarantine). Provides location identity that Inventory and Operations reference. |
| **Catalog** | Item master: items/SKUs, units of measure and UoM conversions, barcodes/GTINs, item attributes, categories, lot/serial tracking flags. Source of truth for what can be stocked; does not hold quantities. |
| **Inventory** | The core. Owns the **immutable Inventory Ledger** (append-only stock movements) and the **Stock Balance projection** (reconcilable, rebuildable). Owns adjustments and transfers as ledger-affecting operations, stock statuses (available/held/quarantine), and reservations. |
| **Inbound** | Receiving: purchase/inbound orders (or ASN), receipts, and posting receipts into the ledger. Owns receiving discrepancies and hands putaway tasks to InternalOperations. |
| **InternalOperations** | Intra-warehouse movement: putaway, replenishment moves, internal transfers between locations, cycle-count task execution. Generates ledger movements via Inventory ports. |
| **Outbound** | Fulfillment: sales/outbound orders, allocation/reservation, pick lists, pick confirmation, packing, and ship confirmation. Ship confirm posts issue movements to the ledger. |
| **Returns** | Reverse logistics: RMA, return receipts, disposition (restock/scrap/quarantine), and the ledger movements those create. |
| **Quality** | Quality holds, inspections, quality orders, and disposition decisions that move stock between statuses (quarantine → available/scrap). |
| **Replenishment** | Min/max and demand-driven replenishment planning; proposes replenishment/transfer/purchase suggestions. Planning only — execution flows through InternalOperations/Inbound. |
| **Reporting** | Read-optimized query surface and exports over other modules' data (via their contracts or read models). No writes. Owns export jobs and report definitions. |
| **Integrations** | External system connectivity: the **Outbox dispatcher**, webhook subscriptions + signing + retry/replay/dedupe, inbound integration endpoints, and integration-client credentials mapping. |
| **Notifications** | User/system notifications (email, in-app, push hooks) triggered by domain/integration events. Delivery adapters live here. |
| **Audit** | Tamper-evident audit log (who/what/when/before-after/reason/result), separate from application logs. Append-only; read by Auditor role and compliance exports. |

### Allowed inter-module dependencies (contracts only)

```mermaid
graph LR
    subgraph Foundation
      ORG[Organizations]
      IA[IdentityAccess]
      WH[Warehouses]
      CAT[Catalog]
    end
    INV[Inventory]
    IN[Inbound]
    IO[InternalOperations]
    OUT[Outbound]
    RET[Returns]
    QA[Quality]
    REP[Replenishment]
    RPT[Reporting]
    INT[Integrations]
    NOT[Notifications]
    AUD[Audit]

    IA --> ORG
    WH --> ORG
    CAT --> ORG
    INV --> CAT & WH & ORG
    IN --> INV & CAT & WH
    IO --> INV & WH
    OUT --> INV & CAT & WH
    RET --> INV & OUT & CAT
    QA --> INV & WH
    REP --> INV & CAT & WH
    RPT --> INV & CAT & OUT & IN & WH
    INT -. outbox/events .-> INV & OUT & IN
    NOT -. events .-> OUT & IN & QA
    AUD -. audit sink .-> IA
```

Reading the graph: solid arrows are synchronous contract calls (A depends on B's `*.Contracts`). Dotted arrows are event-driven (module publishes domain events → Outbox → Integrations/Notifications consume). **No module reaches into another's internals.** Foundation modules (Organizations, IdentityAccess, Warehouses, Catalog) are depended upon but depend on little.

---

## 5. Cross-cutting concerns

| Concern | Where it lives | How |
|---|---|---|
| **Validation** | API (shape) + Domain (invariants) | API validates request shape/ranges (DataAnnotations/minimal validators) → 400 with field details. Domain enforces business invariants (never negative available stock, etc.) → business-rule ProblemDetails. Never rely on client validation. |
| **AuthN** | Host middleware | JWT bearer validated against external OIDC. `sub`/`org`/roles → claims principal. |
| **AuthZ** | Application + IdentityAccess | Policy-based + permission checks + org/warehouse scope check on every request. Object-level checks in use cases (see SECURITY_MODEL). |
| **Logging** | Host + OpenTelemetry | Structured logs with correlation id, org id, warehouse id, user id — never secrets/PII. |
| **Error handling** | Host `IExceptionHandler` + ProblemDetails | RFC 9457, stable error codes, no stack traces in prod (see API_GUIDELINES). |
| **Idempotency** | Application + Infrastructure | `Idempotency-Key` header on sensitive ops; key+request-hash stored, replay returns stored result. |
| **Concurrency** | Domain (row version) + API (ETag/If-Match) | Optimistic; `xmin`/rowversion token; 409 on mismatch. |
| **Outbox** | Infrastructure (per module) + Integrations (dispatcher) | Domain event → outbox row in same transaction → background dispatcher publishes reliably. |
| **Background jobs** | Worker host (`IHostedService`) | Outbox dispatch, webhook ret/replay, big bulk imports, balance rebuild, reconciliation. |
| **Multi-tenancy** | Cross-cutting filter + explicit scope | Shared DB, `OrganizationId` row scoping via EF global query filter + explicit checks; tenant-isolation tests. |

---

## 6. Aspire 13.x in development

Aspire is our **dev-time orchestrator only**. The AppHost project wires up the local topology so a developer runs one thing and gets the whole platform.

```mermaid
graph TD
    AppHost["WarehousePlatform.AppHost<br/>(dev orchestration — NOT deployed)"]
    AppHost --> API["Api host"]
    AppHost --> Worker["Worker host"]
    AppHost --> PG[("PostgreSQL 18")]
    AppHost --> Cache[("Redis / cache")]
    AppHost --> KC["Keycloak 26 (dev realm)"]
    AppHost --> OTEL["OTEL / Aspire dashboard"]
    API --> PG
    API --> Cache
    API --> KC
    Worker --> PG
    Worker --> Cache
    API -. traces/logs/metrics .-> OTEL
    Worker -. traces/logs/metrics .-> OTEL
```

**Explicitly:** In production the API and Worker are plain ASP.NET Core / .NET hosts deployed to containers/VMs with real managed Postgres, real cache, real IdP, real OTEL collector. **The AppHost is never deployed and is not a runtime dependency.** It exists to give parity locally (service discovery, connection strings, dashboard) with zero manual `docker run`.

---

## 7. Model separation — four distinct model families

Never let one class serve two masters.

| Model family | Lives in | Shape driven by | Example |
|---|---|---|---|
| **Domain model** | `*.Domain` | Business invariants | `InventoryLedgerEntry` value object, `Receipt` aggregate |
| **Persistence model** | `*.Infrastructure` | DB schema / EF mapping | EF entity + `IEntityTypeConfiguration`; may equal domain entity via mapping, but mapping concerns (shadow props, `xmin`) never leak into Domain |
| **API contract (DTO)** | `*.Contracts` / API | Wire stability, versioning | `PostReceiptRequest`, `StockBalanceResponse` |
| **Generated client** | consumer projects | OpenAPI codegen | WPF/MAUI/Blazor typed clients (NSwag/Kiota from `/openapi/v1.json`) |
| **UI view model** | client apps | Screen needs | WPF `ReceiptEditorViewModel` |

Rule: a change to a screen must never force a Domain change, and a DB column rename must never break the wire contract. Mappers between families are explicit and live at the boundary.

---

## 8. Solution & project layout

```
WarehousePlatform.sln
Directory.Packages.props            # Central Package Management
Directory.Build.props               # shared analyzers, nullable, langversion
/docs                               # this folder
/src
  /Bootstrap
    WarehousePlatform.Api           # ASP.NET Core host, controllers wiring, ProblemDetails, OpenAPI
    WarehousePlatform.Worker        # background host: outbox dispatch, jobs, reconciliation
    WarehousePlatform.AppHost       # Aspire 13 dev orchestration (NOT deployed)
    WarehousePlatform.ServiceDefaults# OTEL, health checks, resilience defaults (shared)
  /BuildingBlocks
    WarehousePlatform.SharedKernel  # base VOs (Money, Quantity, OrgId), Result, guards — NO infra
    WarehousePlatform.Abstractions  # cross-module port contracts: IClock, IIdGenerator, IOutbox
    WarehousePlatform.Web           # ProblemDetails mapping, pagination, idempotency filter, ETag helpers
  /Modules
    /Inventory
      WarehousePlatform.Inventory.Domain
      WarehousePlatform.Inventory.Application
      WarehousePlatform.Inventory.Infrastructure
      WarehousePlatform.Inventory.Contracts
      WarehousePlatform.Inventory.Api          # controllers (referenced by host)
      WarehousePlatform.Inventory.Tests
    /Catalog   ... (same 6-project shape)
    /Warehouses ...
    /Inbound ...  /InternalOperations ...  /Outbound ...  /Returns ...
    /Quality ...  /Replenishment ...  /Reporting ...  /Integrations ...
    /Notifications ...  /Organizations ...  /IdentityAccess ...  /Audit ...
/tests
  WarehousePlatform.ArchitectureTests   # ArchUnitNET: layering + module isolation rules
  WarehousePlatform.IntegrationTests     # Testcontainers (Postgres, Keycloak), API contract tests
```

Notes:
- A module that has no meaningful domain logic (e.g. **Reporting**) may omit `.Domain` and keep only Application/Infrastructure/Contracts/Api — *no empty layers*.
- `ServiceDefaults` + `Abstractions` are the only things every module may reference.
- The host composes modules via a per-module `IModuleRegistration` extension (`AddInventoryModule`, `MapInventoryEndpoints`) — the only place modules are assembled.

---

## 9. Layer-dependency diagram (canonical)

```mermaid
graph TD
    subgraph Host
      H1[Api host] & H2[Worker host]
    end
    subgraph "Module (e.g. Inventory)"
      MA[Api] --> AP[Application]
      AP --> DO[Domain]
      IF[Infrastructure] --> AP
      IF --> DO
      CT[Contracts]
    end
    H1 --> MA
    H1 --> IF
    H2 --> IF
    AP -. depends on other module .-> CT
    classDef dom fill:#1b5e20,color:#fff
    classDef app fill:#0d47a1,color:#fff
    classDef inf fill:#4a148c,color:#fff
    classDef api fill:#e65100,color:#fff
    class DO dom
    class AP app
    class IF inf
    class MA api
```

The host is the **only** project allowed to reference both a module's `Api` and its `Infrastructure` (to compose DI + endpoints). Everything else obeys inward-only dependencies.

---

## 10. Architecture decisions to record as ADRs (index)

| ADR | Decision | Status |
|---|---|---|
| 0001 | Modular monolith over microservices | Accepted |
| 0002 | No generic repository; specialized repos only | Accepted |
| 0003 | No CQRS/MediatR/event-bus by default | Accepted |
| 0004 | Immutable ledger + rebuildable balance projection | Accepted |
| 0005 | Multi-tenancy: shared DB + row scoping first | Accepted |
| 0006 | Outbox for external events; domain events in-module | Accepted |
| 0007 | External OIDC; no hand-rolled OAuth; OpenIddict only after ADR | Accepted |
| 0008 | PostgreSQL primary, SQL Server optional → provider-neutral EF | Accepted |

Any deviation (adding MediatR, a generic repo, a message bus, DB-per-tenant) requires a new ADR that names the concrete pain it removes.
