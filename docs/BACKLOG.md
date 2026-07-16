# WarehousePlatform — Product & Tech Backlog

Status: PHASE-00 baseline. Date: 2026-07-16. Owner: Principal Architect.
Rule: **deferred work is logged with a reason for deferral** — never silently dropped. A backlog item is a decision to *not build now*, with the trigger for reconsidering.

Tier: **T1** (likely next after core), **T2** (future edition / on demand), **T3** (speculative / research). Target: a PHASE-xx or "Future".

---

## 1. Advanced Outbound / Picking

| ID | Item | Tier | Reason deferred | Target / trigger | Depends on |
|----|------|------|-----------------|------------------|-----------|
| B-01 | Wave picking algorithm | T2 | Core does single/basic pick first; wave logic is heavy and needs real volume data | Future / high-throughput pilot | PHASE-07 basic pick, ledger |
| B-02 | Cluster & batch picking | T2 | Same as wave; optimize only once real order patterns exist | Future | B-01 |
| B-03 | Zone picking & pick-to-cart | T2 | Requires topology maturity + labor model | Future | PHASE-03 topology |
| B-04 | Task interleaving (putaway + pick in one trip) | T3 | Optimization; premature before task engine exists | Future | task engine |
| B-05 | Route/path optimization in warehouse | T3 | Needs bin-coordinate model + solver; no current need | Research | topology coordinates |
| B-06 | Slotting optimization | T3 | Data-hungry; needs movement history | Research | historical ledger data |

## 2. Data capture & hardware

| ID | Item | Tier | Reason deferred | Target / trigger | Depends on |
|----|------|------|-----------------|------------------|-----------|
| B-07 | RFID capture | T3 | Hardware-dependent; API is capture-agnostic for now | On customer demand | integration ports |
| B-08 | Voice picking | T3 | Client/hardware concern; API stays neutral | On demand | client apps |
| B-09 | Label designer (visual) | T2 | Ship fixed templates first; designer is a big UI effort | Future | printing port |
| B-10 | Robotics / automation (AS/RS, AMR) integration | T3 | Major integration; out of scope for pilot | Future | Integrations module maturity |

## 3. Yard / labor / advanced ops

| ID | Item | Tier | Reason deferred | Target / trigger | Depends on |
|----|------|------|-----------------|------------------|-----------|
| B-11 | Yard management (docks, trailers, appointments) | T2 | Distinct domain; not needed for core inbound/outbound | Future | Inbound/Outbound stable |
| B-12 | Labor management (productivity, standards) | T3 | Needs task/time data first | Future | task engine + history |

## 4. Valuation & finance

| ID | Item | Tier | Reason deferred | Target / trigger | Depends on |
|----|------|------|-----------------|------------------|-----------|
| B-13 | FIFO/weighted-average valuation layer | T1 | Core does basic valuation; full costing layers are complex and money-critical → own phase | Future (post PHASE-09) | ledger, cost model |
| B-14 | Landed cost (freight/duty allocation) | T2 | Depends on valuation layer + purchasing data | Future | B-13, purchasing integ |
| B-15 | Cost adjustments / revaluation | T2 | Needs valuation layer + approval flow | Future | B-13, approvals |

## 5. Integrations & intelligence

| ID | Item | Tier | Reason deferred | Target / trigger | Depends on |
|----|------|------|-----------------|------------------|-----------|
| B-16 | Accounting/ERP integration (post GL) | T1 | API-First outbox enables it; specific connectors on demand | On customer demand | outbox (PHASE-09) |
| B-17 | Purchasing integration (PO → receipt) | T1 | Core receiving works standalone first | Future | Inbound |
| B-18 | Sales/OMS integration (order → outbound) | T1 | Core outbound works standalone first | Future | Outbound |
| B-19 | AI demand forecasting / replenishment suggestions | T3 | Needs history + is speculative; basic replenishment first | Research | Replenishment + Reporting |

## 6. Platform / scale / architecture

| ID | Item | Tier | Reason deferred | Target / trigger | Depends on |
|----|------|------|-----------------|------------------|-----------|
| B-20 | Multi-company SaaS commercial edition | T2 | Start single-org/standalone (ASSUMPTIONS A-03); SaaS is a productization step | Future | isolation proven |
| B-21 | Schema-per-org / DB-per-org isolation | T2 | Shared-DB + OrgId scoping first; escalate only for a tenant that requires physical isolation | On demand | isolation tests green |
| B-22 | Message broker (RabbitMQ/Kafka) for external events | T2 | DB outbox suffices at current scale; broker needs an ADR | On measured need | outbox stable; ADR |
| B-23 | Redis distributed cache | T2 | DB-first (ASSUMPTIONS A-12); add only on measured contention | On measured need | ADR |
| B-24 | Additional DB provider hardening (SQL Server 2025 full parity) | T2 | Postgres primary; SQL Server kept as smoke-tested option, not fully hardened | When a deployment mandates SQL Server primary | ADR-0002 |
| B-25 | CQRS / read-model separation for heavy reporting | T3 | No proven read/write contention yet; would need an ADR | On measured need | Reporting load data |

## 7. Client apps (beyond PHASE-11 prototypes)

| ID | Item | Tier | Reason deferred | Target / trigger | Depends on |
|----|------|------|-----------------|------------------|-----------|
| B-26 | Full WPF back-office application | T1 | PHASE-11 builds prototypes only; full app is PHASE-13 backlog | PHASE-13 | stable API + SDK |
| B-27 | Full MAUI mobile (Android/iOS/MacCatalyst/Windows; no Linux) | T1 | Prototype first; full offline-capable mobile is large | PHASE-13 | SDK, offline sync |
| B-28 | Full Blazor Web App (BFF, server-side tokens) | T1 | Prototype first | PHASE-13 | SDK, BFF pattern |
| B-29 | Advanced offline sync for mobile (conflict resolution, queue) | T2 | Idempotent API enables basic offline; full sync engine is complex | Future | idempotency (PHASE-04/05) |
| B-30 | Client automated test matrix (per-platform UI) | T2 | Server is the value; client UI automation deferred to full client build | PHASE-13 | full clients |
| B-31 | OpenAPI response-type refinement (typed `/me` + `/dashboard/summary`; declared decimal formats) | T2 | Surfaced by PHASE-11 SDK generation: undeclared response schemas → `Stream`, decimal fields → `UntypedNode`. Non-breaking; touches many endpoints so out of PHASE-11 client scope | When SDK ergonomics warrant | ADR-0014 |

---

Review cadence: backlog is re-read at every phase gate. When a phase defers work, it must add or reference a row here with a reason. Items promoted into a phase get a Traceability row and leave "Planned" status.
