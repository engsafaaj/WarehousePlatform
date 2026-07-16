# ROADMAP.md — Full client platforms & advanced capabilities (post-pilot)

> **This is a roadmap, not a commitment.** Every item below is **out of scope** for the current program
> (the piloted API + PHASE-11 prototype clients + PHASE-12 deployment). Nothing here is built, tested, or
> deployed until it is **promoted** into a real, scoped `PHASE-XX` with its own 24-section plan and ADR(s).
> This document is the output of [PHASE-13](phases/PHASE-13.md); it exists so future teams inherit
> direction, not a blank page. The tiered task list lives in [BACKLOG.md](BACKLOG.md); this file adds the
> **wave sequencing and dependency graph**.

## Where we are (done)

PHASES 01–12 delivered: a hardened, API-first inventory platform (immutable ledger + rebuildable
balances), thin WPF/MAUI/Blazor **prototype** clients on a generated SDK (PHASE-11), and a **deployment**
path to the SQL Server pilot host with a controlled migration step (PHASE-12). The roadmap begins **after
the pilot returns feedback** ([PHASE-12](phases/PHASE-12.md) close-out).

## Guardrails for every future item

- Respect the core invariants: **immutable append-only ledger + rebuildable balance projection**, tenant
  isolation, idempotency, UTC storage, provider-neutral EF. Any change to inventory semantics needs an ADR.
- The **API stays the single source of truth**; clients never implement inventory rules.
- Promotion is mandatory (see the process at the end). Don't pull a backlog item into an unrelated phase.

## Wave sequencing (earlier waves unblock later ones)

```
Wave A  Full first-party clients ........ depends on: piloted API + PHASE-11 prototype learnings
Wave B  Automation & data capture ....... depends on: Wave A clients
Wave C  Advanced operations ............. depends on: Waves A–B + mature ops data
Wave D  External integrations & AI ...... depends on: integrations layer (09) + data maturity
Wave E  Commercialization ............... depends on: everything stable + multi-tenant maturity
```

---

## Wave A — Full first-party clients
*Depends on: PHASE-12 piloted API; PHASE-11 prototype learnings.*

| # | Item | Builds on | Notes |
|---|------|-----------|-------|
| A1 | **WPF full operational system** | PHASE-11 WPF prototype, stable API | Complete back-office/admin UI across all modules; role-driven; bilingual AR/EN + RTL. BACKLOG B-26. |
| A2 | **MAUI warehouse worker app** | PHASE-11 MAUI prototype, **A4** | Full task-driven mobile ops (receive/putaway/pick/pack/count) with robust offline. BACKLOG B-27. |
| A3 | **Blazor admin portal** | PHASE-11 Blazor prototype, reporting (09) | Full tenant/admin/reporting portal (BFF). BACKLOG B-28. |
| A4 | **Advanced offline sync** | MAUI prototype queue, server idempotency (04) | Conflict resolution, durable queue, delta sync, idempotent replay at scale. **Unblocks A2.** BACKLOG B-29. Needs concurrency/idempotency tests as rigorous as PHASE-04. |

## Wave B — Warehouse automation & data capture
*Depends on: Wave A clients.*

| # | Item | Builds on | Notes |
|---|------|-----------|-------|
| B5 | **Label designer** | Inbound/outbound label hooks (05/07) | User-defined label templates + print pipeline. |
| B6 | **RFID** | Serial/lot model (04), a data-capture abstraction | RFID read/write, tag-to-serial/lot mapping. |
| B7 | **Voice picking** | MAUI worker app (A2), picking (07) | Hands-free pick workflows. |

## Wave C — Advanced operations
*Depends on: Waves A–B + mature operational data.*

| # | Item | Builds on | Notes |
|---|------|-----------|-------|
| C8 | **Wave / cluster / zone picking** | Outbound (07), worker app (A2) | Advanced picking strategies **explicitly deferred from PHASE-07**. BACKLOG picking item. Needs rigorous concurrency tests. |
| C9 | **Yard management** | Topology (03), inbound/outbound | Docks, trailers, appointments, gate. New schema + ADR. |
| C10 | **Labor management** | Task engine across ops phases | Task assignment, standards, productivity. |
| C11 | **Slotting optimization** | Movement history (04), reporting (09) | Data-driven location assignment. |
| C12 | **Robotics / automation integration** | Integrations (09), yard/labor | AS/RS, AGV/AMR, conveyor. Event-throughput SLOs. |

## Wave D — External integrations & intelligence
*Depends on: the integrations layer (PHASE-09) + data maturity.*

| # | Item | Builds on | Notes |
|---|------|-----------|-------|
| D13 | **Accounting integration** | Outbox/integrations (09), valuation decisions | Financial posting/valuation export. |
| D14 | **Purchasing / sales integration** | Replenishment suggestions (09), ERP connectors | Turn recommendation-only suggestions into real POs/SOs. |
| D15 | **AI-assisted forecasting** | Movement history (04/09), reporting | Demand/replenishment forecasting; own metrics + load testing. |

## Wave E — Commercialization
*Depends on: everything stable + multi-tenant maturity.*

| # | Item | Builds on | Notes |
|---|------|-----------|-------|
| E16 | **Multi-company SaaS commercial edition** | Tenant scoping (02), hardening (10), deployment (12) | Hardened multi-tenant isolation (evaluate shared-DB vs DB-per-tenant), billing, onboarding, SLAs. May require a rehearsed tenancy-model migration. BACKLOG B-20/B-21. Dedicated tenant-isolation hardening review. |

---

## Dependency graph (condensed)

```
PHASE-12 pilot ──► A1 WPF ─┐
                   A3 Blazor ┼─► (mature clients)
      A4 offline ──► A2 MAUI ┘
                              ├─► B5 labels, B6 RFID, B7 voice
                              └─► C8 wave-pick, C9 yard, C10 labor, C11 slotting, C12 robotics
PHASE-09 integrations ──────────► D13 accounting, D14 purchasing/sales, D15 forecasting
all stable + tenancy mature ────► E16 SaaS edition
```

## Promotion process (backlog item → real phase)

1. Pick an item consistent with wave sequencing and with its dependencies satisfied.
2. Run discovery; write a full 24-section `docs/phases/PHASE-XX.md` and the ADR(s) it needs.
3. Validate it does not violate core invariants (ledger immutability, tenant isolation, contract compatibility).
4. Schedule and implement under the normal one-phase-per-session + Quality-Gate process.
5. Update this ROADMAP (mark the item promoted, link the phase), [BACKLOG.md](BACKLOG.md), and the brain files.

## Out of scope (restated)

None of the 16 items is being built now. This document and the gate reviews are the defence against scope
creep pulling any of them into the pilot. Keep the shared-DB tenant scoping clean so the SaaS tenancy model
(E16) stays a feasible future change rather than a regret.
