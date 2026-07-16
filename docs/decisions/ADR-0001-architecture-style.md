# ADR-0001 — Architecture Style: Modular Monolith + Clean/Hexagonal

- Status: **Accepted**
- Date: 2026-07-16
- Deciders: Principal Architect (solo maintainer)
- Related: ADR-0002 (database), ADR-0004 (inventory ledger), RISKS R-05

## Context

WarehousePlatform is an API-First warehouse/inventory platform built and maintained by a single developer, targeting on-prem/private/public cloud deployments. It has many bounded areas (IdentityAccess, Organizations, Warehouses, Catalog, Inventory, Inbound, InternalOperations, Outbound, Returns, Quality, Replenishment, Reporting, Integrations, Notifications, Audit).

The tempting default in 2026 is microservices + CQRS + a message bus + MediatR. For a solo maintainer with no proven scale problem, that is operational cost and cognitive load with no return: distributed transactions across a ledger, eventual-consistency bugs, N deployment pipelines, and per-service observability — to serve a workload that fits comfortably in one process.

We need clear internal boundaries (so modules don't rot into a big ball of mud) **without** paying the distributed-systems tax.

## Decision

Adopt a **Modular Monolith**: one deployable process, internally partitioned into modules with explicit boundaries. Each module follows **Clean / Hexagonal architecture**:

- **Domain** layer holds entities, value objects, invariants, domain events. It references **no** EF Core, no ASP.NET Core, no infrastructure. (Enforced by ArchUnitNET.)
- **Application** layer holds use cases and ports (interfaces). Provider-neutral.
- **Infrastructure** layer implements ports (EF Core repositories, external adapters).
- **Web/API** host wires modules and exposes `/api/v1`.

Module boundaries are explicit: a module exposes a public contract; other modules do not reach into its internals. Domain events are **in-module**; cross-module/external communication uses the **Outbox** pattern (ADR-0004), not an in-process event bus by default.

**Rejected by default (require a specific ADR to adopt):**
- **Microservices-by-default** — no. Split out a service only when a concrete scaling/isolation/independent-deploy need is proven for a specific module.
- **CQRS / MediatR-by-default** — no. Use plain use-case handlers/services. Introduce read/write separation or a mediator only where a module demonstrates a real need (documented in a follow-up ADR).

## Consequences

**Positive**
- Single deployable, single migration step, single observability surface — matches solo-maintainer capacity (RISKS R-13).
- Transactional consistency for the ledger is trivial (same DB, same transaction) — no sagas.
- Refactoring across modules is cheap (compile-time references), so boundaries can evolve.
- Clean/Hexagonal keeps Domain testable in isolation (fast unit tests, no I/O).

**Negative / cost**
- Discipline required: without enforcement, module boundaries erode. Mitigated by ArchUnitNET boundary tests in every CI run.
- A single process means one scaling unit; a genuinely hot module can't scale alone. Accepted now; extractable later precisely *because* boundaries are explicit.
- "Monolith" carries stigma; must be communicated as *modular*, not big-ball-of-mud.

**Neutral**
- Modules can later be extracted into services with limited blast radius, since they already talk via contracts + outbox.

## Alternatives considered

| Alternative | Why not (now) |
|-------------|---------------|
| Microservices from day one | Operational + cognitive cost with no proven scale need; distributed ledger transactions are a nightmare; solo maintainer. |
| CQRS + MediatR everywhere | Indirection without payoff at this scale; harder to trace; adds a dependency (ADR-0001/DEPENDENCIES rejects by default). |
| Layered monolith (no module boundaries) | Rots into a big ball of mud; no isolation tests possible. |
| Event-sourced everything | Overkill; only the **inventory ledger** benefits from append-only semantics (ADR-0004), and it gets them without full event sourcing of every aggregate. |

Reconsider if: a specific module shows a hard, measured need for independent scaling or deployment, or read/write contention justifies CQRS — each via its own ADR.
