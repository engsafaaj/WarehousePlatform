# ADR-0002 — Database: PostgreSQL 18 Primary, SQL Server 2025 Optional Secondary

- Status: **Accepted**
- Date: 2026-07-16
- Deciders: Principal Architect
- Related: ADR-0001, ADR-0004, RISKS R-06, R-07, R-17, ASSUMPTIONS A-02, A-06

## Context

The platform needs a relational store for the inventory ledger, stock balances, catalog, and all module data. Requirements that bear on the choice: `decimal` for quantity/money (exact `numeric`), optimistic concurrency, immutable append-only ledger with reconcilable projections, multi-tenant `OrganizationId` scoping, filtered/partial unique indexes (e.g. one active serial location), and controlled migrations from an empty DB.

Deployments vary: some customers are Postgres-friendly (open source, on-prem/cloud), some are Microsoft shops that mandate SQL Server. We do not want provider lock-in leaking into Domain/Application code.

Stack is pinned: Npgsql.EntityFrameworkCore.PostgreSQL 10.0.x on PostgreSQL 18, Microsoft.EntityFrameworkCore.SqlServer 10.0.x on SQL Server 2025, EF Core 10.

## Decision

- **PostgreSQL 18 is the primary database.** Development, CI (Testcontainers), staging, and default production run Postgres 18 via Npgsql EF Core 10.
- **SQL Server 2025 is an optional secondary provider**, selectable per deployment for customers who require it. It is kept working via a smoke-tested subset in CI, not fully hardened for parity (see BACKLOG B-24).
- **EF Core usage is provider-neutral.** No provider-specific SQL or types in Domain or Application. Provider-specific concerns (concurrency token mapping — Postgres `xmin` vs SQL Server `rowversion`; `numeric`/`decimal` precision; filtered index syntax) live only in the Infrastructure layer, behind the same abstractions. Enforced by ArchUnitNET (no `Npgsql.*` / SQL-Server-only types outside Infrastructure).
- **SQLite is allowed for local scratch only** — never for production and never as the oracle for database-behaviour tests (those use Testcontainers real Postgres, per TEST_STRATEGY R3).
- **Decimal precision:** quantity `numeric(18,4)`, cost/money `numeric(18,6)` (ASSUMPTIONS A-06, pending validation before PHASE-04 freezes the ledger schema). Never float/double for qty/money.
- **Optimistic concurrency:** row version / concurrency token (Postgres `xmin`, SQL Server `rowversion`) surfaced as ETag at the API (per pinned architecture).

## Consequences

**Positive**
- Postgres 18 gives exact `numeric`, `xmin` concurrency, partial/filtered unique indexes, strong open-source posture, and cheap Testcontainers testing.
- Provider-neutral EF keeps the SQL Server door open without dual-writing business logic.
- Real-Postgres tests catch precision/concurrency/index issues that in-memory/SQLite would hide (RISKS R-06, R-17).

**Negative / cost**
- Two providers = two sets of migrations to keep applying-from-empty (RISKS R-07); mitigated by CI running migration-from-empty on both (SQL Server as a smaller smoke subset).
- Provider-neutral discipline forbids some tempting Postgres-only features in shared layers; those must be isolated in Infrastructure.
- Full SQL Server parity is deferred (BACKLOG B-24); a customer mandating SQL Server *primary* triggers hardening work.

## Alternatives considered

| Alternative | Why not |
|-------------|---------|
| SQL Server primary | Licensing cost; Postgres offers equivalent capability for our needs at lower cost; but kept as secondary for Microsoft shops. |
| Postgres only, no SQL Server support | Closes the door on a real class of customers unnecessarily; provider-neutral EF makes secondary support cheap. |
| NoSQL / document store for ledger | Ledger needs ACID transactions + exact decimal + relational projections; document stores add consistency risk with no benefit here. |
| Event store product | Over-engineered; append-only ledger semantics achieved with a normal table + immutability rules (ADR-0004). |
| SQLite in production | Insufficient concurrency; diverges from Postgres semantics. |

Reconsider if: a pilot mandates SQL Server as primary (→ promote to hardened parity, BACKLOG B-24), or real data invalidates the chosen decimal precisions (ASSUMPTIONS A-06).
