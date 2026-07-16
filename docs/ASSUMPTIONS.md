# WarehousePlatform — Assumptions Register

Status: PHASE-00 baseline. Date: 2026-07-16. Owner: Principal Architect.
An assumption is something we are treating as true to make progress, that could be wrong. Each has a validation plan. **Unresolved / open questions are marked explicitly.**
Status: Assumed (working, unvalidated) · Validated · Rejected · Superseded.

---

| ID | Assumption | Rationale | Impact if wrong | Validation plan | Status |
|----|------------|-----------|-----------------|-----------------|--------|
| A-01 | The pinned **.NET 10.0.301 stack is authoritative and stable** for the whole build; no upgrades recommended | Installed on build machine; LTS to 2028-11-14; churn avoidance | Rework if a pinned package is unavailable/broken; some APIs differ across previews | CI restores/builds on the exact stack; Testcontainers pins images; smoke build in PHASE-01 | Assumed |
| A-02 | **PostgreSQL 18 is the primary database**; SQL Server 2025 is an optional secondary | Cost, features, `xmin` concurrency, filtered indexes, open source | If a deployment mandates SQL Server as primary, provider-parity work grows | Provider-neutral EF (ADR-0002); SQL Server smoke subset in CI; revisit if a pilot demands SQL Server primary | Assumed |
| A-03 | **Single-org / standalone deployment first**; multi-tenant via shared DB + `OrganizationId` scoping is the initial model | Simplicity; most early pilots are single-org; scoping is forward-compatible | If a large multi-tenant SaaS need arrives early, schema-per-org / db-per-org may be needed sooner | Isolation tests (S13, S14) prove scoping now; schema/db-per-org kept as future option (BACKLOG) | Assumed |
| A-04 | An **external OIDC provider is available** (Keycloak 26 in dev; customer IdP in prod) | Don't build OAuth from scratch (ADR-0003); standard integration | If no external IdP, must self-issue → OpenIddict path activates (currently Proposed) | Confirm per deployment; OpenIddict OSS fallback designed but not built | Assumed |
| A-05 | **decimal (never float/double)** is used for all quantity and money values | Rounding correctness; inventory is money-adjacent | Any float leak causes silent rounding corruption | Type enforced; architecture test forbids float/double in Domain qty/money; DB numeric columns | Validated (policy) |
| A-06 | Chosen precisions: **quantity `numeric(18,4)`**, **cost/money `numeric(18,6)`** | Covers UOM fractions and unit-cost granularity typical for WMS | If real data needs more scale (e.g. chemicals, precious metals), migration + recompute | **OPEN QUESTION** — validate against real item/UOM data before PHASE-04 freezes ledger schema; DB precision tests | Assumed (open) |
| A-07 | **UTC everywhere** for storage; local/zone conversion at the edge/client | Avoids DST/ambiguity bugs; ledger timestamps must be monotonic-comparable | If a requirement needs stored local/business-day boundaries, need explicit timezone handling per warehouse | Domain uses `DateTimeOffset`/UTC; tests assert no local-time storage; warehouse business-day rule revisited in reporting (PHASE-09) | Assumed |
| A-08 | **No negative stock by default** — balance cannot go below zero unless an explicit, configured, audited exception | Prevents phantom inventory; correctness over convenience | If a business truly needs backorder/negative allowance, need a configurable, audited policy switch | Domain rule + DB check constraint; S03 test; policy switch is a future config item (BACKLOG) if requested | Assumed |
| A-09 | **Posted documents/ledger entries are immutable**; corrections only via reversing/correcting documents | Auditability; append-only source of truth (ADR-0004) | If users expect to "edit" a posted receipt, UX/process change needed (but not data model) | No update/delete path in domain/API for posted entries; reversal flow (S10); architecture/domain tests | Validated (policy) |
| A-10 | **One phase per session**; no phase advances before its quality gate passes | Solo maintainer; bounded blast radius; forces gate discipline | Slower calendar throughput; but higher correctness | Enforced by process + QUALITY_GATES.md; handoff notes per phase | Assumed |
| A-11 | **Aspire is dev-time only**; the deployed app has no AppHost runtime dependency | Aspire orchestrates local dev; production uses plain containers | If someone couples runtime to Aspire, deployment portability breaks | App runs via `dotnet run`/container without AppHost; verified in PHASE-01/12 | Assumed |
| A-12 | **Redis is optional**, not required from start; idempotency + outbox live in the DB | Fewer moving parts; DB is transactionally consistent with the ledger | If throughput demands a cache/broker, add later with an ADR | Start DB-only; measure; Redis/broker in BACKLOG with trigger conditions | Assumed |
| A-13 | **SDK/client generation from OpenAPI** (Kiota or NSwag — choice pending ADR) is sufficient for consumer apps | API-First; contract is the source of truth (ADR-0005) | If generated SDKs are inadequate, hand-written clients cost more | Prototype generation in PHASE-11; choose tool in an ADR then | Assumed (open) |
| A-14 | Attachments/object storage is **not needed from day one** | Early phases don't require binary blobs | If early quality/returns evidence needs images, add object-storage port sooner | Abstract behind a port; enable storage when a phase requires it | Assumed |

Open questions to resolve before they harden (do not let a phase freeze these silently):
- **A-06** decimal precisions — validate against real catalog/UOM data before PHASE-04.
- **A-13** SDK generator choice — decide with an ADR in PHASE-11.
- **A-04** self-issuing (OpenIddict) — remains Proposed until a deployment lacks an external IdP.
