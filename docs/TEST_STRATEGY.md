# WarehousePlatform — Test Strategy

Status: PHASE-00 baseline. Owner: Principal Architect / QA lead. Date: 2026-07-16.
Stack: .NET 10.0.301, C# 14, xUnit v3 (3.2.x), Testcontainers .NET 4.13.x, ArchUnitNET, PostgreSQL 18 (primary), SQL Server 2025 (optional secondary).

This document is bilingual-team facing. Terms are kept in English (the code language); prose is deliberately concrete so a new contributor can act without a meeting.

---

## 1. Core rules (non-negotiable)

| # | Rule | Why |
|---|------|-----|
| R1 | **Tests are written WITH the code, not after.** A PR that adds behaviour without adding/adjusting tests does not pass review. | Retrofitted tests document what the code *does*, not what it *should* do; they pass vacuously. |
| R2 | Domain layer tests use **no I/O, no mocks of infrastructure** — pure objects only. | Domain never references EF Core/ASP.NET (Clean/Hexagonal). If a domain test needs a DB, the layering is already broken. |
| R3 | Integration + Database tests run against **real PostgreSQL via Testcontainers**, never SQLite, never in-memory provider. | EF Core in-memory and SQLite silently accept things Postgres rejects (concurrency tokens, `numeric` scale, `xmin`, FEFO ordering, unique filtered indexes). |
| R4 | Every mandatory scenario (S01–S20, §6) has at least one automated test with the scenario ID in the test name/trait. | Traceability: a gate can assert "all S* present and green". |
| R5 | The **full suite must be runnable locally** with `dotnet test` + Docker. No test depends on a shared/staging environment. | Reproducibility; solo-maintainer bus factor. |
| R6 | Concurrency, idempotency, isolation, and reconciliation tests are **first-class**, not "nice to have". They are the reason this platform exists. | A warehouse ledger that double-posts or leaks tenants is worse than no software. |

Coverage expectation: **line coverage is a diagnostic, not a target.** Domain + Application layers aim ≥ 85% line / ≥ 80% branch; Inventory module Domain aims ≥ 95%. We do not chase 100% on generated code, DTOs, or EF configuration. A mandatory-scenario gap fails the gate regardless of the coverage number.

---

## 2. The test pyramid

```
                 ┌───────────────────────┐
                 │  E2E / Smoke (few)     │  real deployed stack, post-deploy
                 ├───────────────────────┤
                 │  API functional        │  WebApplicationFactory + Testcontainers
                 │  Contract / Auth /     │
                 │  Tenant / Concurrency  │
                 ├───────────────────────┤
                 │  Integration + DB      │  real Postgres, EF Core, repositories
                 ├───────────────────────┤
                 │  Application unit      │  use-case handlers, fakes for ports
                 ├───────────────────────┤
                 │  Domain unit (many)    │  pure, fast, no I/O   ← widest
                 └───────────────────────┘
   Cross-cutting (run at the level they best fit): Architecture, Migration,
   Backup/Restore, Performance, Load, Security.
```

Rule of thumb by count: Domain unit ≫ Application unit ≫ Integration/DB ≥ API ≫ E2E. If the shape inverts (many API tests, few domain tests) it signals anaemic domain logic — treat as an architecture smell.

---

## 3. Test types → scope → tooling

| Type | Scope / what it proves | Layer under test | Tooling | Runs in CI stage |
|------|------------------------|------------------|---------|------------------|
| **Domain unit** | Invariants, value objects, entity state machines, quantity/UOM math, FEFO/FIFO ordering rules, ledger posting rules — pure logic | Domain | xUnit v3, FsCheck-style property tests optional | unit tests |
| **Application unit** | Use-case orchestration, authorization decisions, idempotency-key handling, mapping, port contracts (with in-memory fakes) | Application | xUnit v3, hand-written fakes (no Moq unless justified) | unit tests |
| **Integration** | Wiring of Application + EF Core repositories + real DB; transactions, outbox write, domain-event dispatch | Application + Infrastructure | xUnit v3, Testcontainers (Postgres 18) | integration tests |
| **Database** | Migrations apply, schema shape, constraints (unique/filtered/check), concurrency token (`xmin`/rowversion), decimal precision, index existence | Infrastructure / schema | Testcontainers (Postgres 18 + SQL Server 2025 subset), `dotnet ef` | integration tests |
| **API functional** | HTTP surface: routes, status codes, Problem Details (RFC 9457), ETag/If-Match, pagination, OpenAPI conformance | Web/API host | `WebApplicationFactory<TEntryPoint>`, Testcontainers, `HttpClient` | integration tests |
| **Contract** | Response/request bodies match published OpenAPI 3.1; generated SDK deserializes real responses; no silent breaking change | Web/API contract | OpenAPI diff (`Microsoft.OpenApi` + custom check), snapshot of `openapi.json` | OpenAPI validation |
| **Architecture** | Layering (Domain has no EF/ASP.NET ref), module boundaries (no cross-module internal reference except via public contracts), naming, no provider-specific leak into Application | Whole solution (assembly scan) | **ArchUnitNET** (NetArchTest rejected: stale/2021) | architecture tests |
| **Authorization** | Every protected endpoint enforces permission/role; anonymous blocked; wrong-scope token blocked; permission matrix honoured | Web/API + Application policy | xUnit v3 + WebApplicationFactory, token forging via test OIDC/JWT signer | integration tests |
| **Tenant Isolation** | Org A cannot read/write Org B data through any endpoint or query path; warehouse A user blocked from warehouse B | Application + Infrastructure (query filters) | xUnit v3 + Testcontainers, 2-org seed | integration tests |
| **Concurrency** | Two parallel operations on the same aggregate resolve correctly (one wins, one gets 409/retry); no lost update; no oversell | Application + DB (optimistic concurrency) | xUnit v3, real parallel tasks against Testcontainers Postgres, `Task.WhenAll` + barrier | integration tests |
| **Idempotency** | Same idempotency key ⇒ exactly one effect; replay returns the original result, not a second movement | Application (idempotency store) + DB | xUnit v3 + Testcontainers | integration tests |
| **Migration (from empty DB)** | `dotnet ef database update` on a **brand-new empty database** produces a working schema; no manual step; repeatable | Infrastructure | Testcontainers (fresh container), `dotnet ef` | integration tests |
| **Backup/Restore** | `pg_dump`/`pg_restore` round-trip preserves ledger + balances; restored DB passes reconciliation | Ops / data | Testcontainers + shell, scheduled (not every PR) | nightly / release |
| **Performance** | Hot paths (ledger post, stock query, pick allocation) within budget for representative data volume | API + DB | BenchmarkDotNet (micro), custom timed harness (macro) | nightly / release |
| **Load** | Sustained concurrent receipts/picks; p95 latency + error rate under target throughput | Deployed API | k6 / NBomber (choice pending ADR); Postgres 18 | staging, pre-release |
| **Security** | SAST (source), dependency CVEs, secret scanning, authn/authz negative tests, injection/authz-bypass attempts | Whole repo + running API | SAST tool (CodeQL/Roslyn analyzers), dependency scan, secret scan, OWASP-style API tests | security scanning |
| **End-to-End** | A full business flow across modules (receive → putaway → pick → pack → ship; return → quality → putaway) through the real API | Full stack | WebApplicationFactory or deployed stack + Testcontainers | staging |
| **Post-deploy Smoke** | Deployed instance is alive: health, auth handshake, one read, one guarded write behind a flag, migrations applied | Deployed environment | lightweight HTTP script / xUnit "smoke" collection | post-deploy |

---

## 4. Tooling decisions & conventions

| Concern | Decision | Note |
|---------|----------|------|
| Test framework | xUnit v3 (3.2.x) | v3 for `IAsyncLifetime`, better parallelism control, native `ITestContext`. |
| Real DB in tests | Testcontainers .NET 4.13.x, `PostgreSqlBuilder` image `postgres:18` | One container per test **collection** (not per test) via a fixture; reset via transaction rollback or truncate-between-tests. |
| API host tests | `WebApplicationFactory<Program>` with a test service override that points EF at the Testcontainers connection string | Keep `Program` partial for `WebApplicationFactory`. |
| Architecture | ArchUnitNET | Rules live in a dedicated `*.ArchitectureTests` project, run every CI build. |
| Mocking | Prefer hand-written fakes / in-memory adapters; a mocking lib only where a fake is genuinely more code | Ports are small by design (Hexagonal) — fakes are cheap. |
| Test data | Deterministic builders (`ItemBuilder`, `LedgerEntryBuilder`), fixed clock, fixed GUIDs where identity matters | No `DateTime.Now`, no `Guid.NewGuid()` in assertions — inject a clock and an id generator. |
| Parallelism | Domain/Application: full parallel. Integration/DB/API: parallel per-collection, each collection owns isolated data (own org id / own schema prefix) | Avoids cross-test bleed on the shared container. |
| Flake policy | A flaky test is a failing test. Quarantine → fix within the same phase or delete. No `[Retry]` on business assertions. | |

Isolation strategy on the shared Postgres container: prefer **per-test transaction that is rolled back**, except for tests that must exercise real commit (concurrency, outbox, idempotency) — those use a unique `OrganizationId`/key namespace and a truncate step in fixture teardown.

---

## 5. Seed / test-data plan

Goal: a single deterministic seed that every isolation, FEFO, concurrency, and reconciliation test can rely on. **No real personal data — ever.** Names/emails are synthetic (`org-a.test`, `worker1@org-a.test`).

| Dimension | Seeded content |
|-----------|----------------|
| Organizations | **Org A** and **Org B** (for every tenant-isolation test). Distinct `OrganizationId` GUIDs, fixed. |
| Warehouses | Org A: WH-A1 (2 zones, dock + storage), WH-A2. Org B: WH-B1. Cross-warehouse isolation uses WH-A1 vs WH-A2 under Org A. |
| Locations | Per warehouse: RECEIVING, QC-HOLD, multiple bins (A-01-01…A-03-04), PACK, SHIP-STAGING, RETURNS, DAMAGE. |
| Items — normal | `ITEM-STD-1` (no lot/serial/expiry). |
| Items — lot | `ITEM-LOT-1` (lot-tracked, expiry-tracked → FEFO). |
| Items — serial | `ITEM-SER-1` (serial-tracked, unique serials). |
| Items — lot+expiry near/expired | `ITEM-LOT-EXP` with 3 lots: expired (2026-01-01), near-expiry (2026-08-01), fresh (2027-06-01). |
| UOM | EACH base; CASE = 12 EACH; PALLET = 48 CASE. Conversions exercised in receiving/picking math tests. |
| Stock states | Available, Reserved, Quarantine/Blocked, Damaged balances pre-seeded for `ITEM-LOT-EXP` and `ITEM-STD-1`. |
| Users / roles | Per org: `admin`, `warehouse-manager`, `receiver`, `picker`, `qc-inspector`, `viewer`. Warehouse-scoped users (WH-A1 only) for warehouse-isolation tests. |
| Documents | A posted receipt + a posted issue on `ITEM-LOT-1` so ledger has history to reverse/reconcile against. |

The seed is code (`TestSeed.Apply(dbContext)`), versioned with the schema, and re-run per collection into a fresh/isolated namespace. Property-based tests generate additional randomized-but-valid data on top.

---

## 6. Mandatory scenarios (S01–S20) as test cases

Each maps to at least one automated test. `Trait("Scenario","S0x")` lets the gate enumerate them. Column *Primary type* is where the definitive assertion lives; most also have a domain-unit sibling.

| ID | Scenario | Expected result | Primary type | Phase |
|----|----------|-----------------|--------------|-------|
| **S01** | Double receipt with **same idempotency key** | Exactly one receipt posted; second call returns the first result (same document id), no second ledger entry | Idempotency | 04/05 |
| **S02** | Duplicate receipt, **different key**, but duplicate business unique ref (e.g. ASN line) | Rejected by unique constraint → 409/Problem Details; no partial ledger | Idempotency + DB constraint | 05 |
| **S03** | Two workers reserve the **last available quantity** | One reservation succeeds, the other fails cleanly (409 / out-of-stock), no oversell, balance never negative | Concurrency | 04/07 |
| **S04** | Two workers **confirm the same serial** | One succeeds; the other rejected (serial already consumed/moved); serial state consistent | Concurrency | 04/08 |
| **S05** | **FEFO pick across two lots** | Allocation consumes earliest-expiry lot first, spills remainder to next lot; ledger shows both lot movements | Domain unit + Integration | 07 |
| **S06** | Ship **expired** stock blocked | Post/allocation rejected; Problem Details cites expiry rule; no ledger issue entry | Domain + API functional | 07/08 |
| **S07** | Ship **quarantined/blocked** stock blocked | Rejected; only Available state is shippable | Domain + API functional | 07/08 |
| **S08** | **Partial transfer** between two locations | Ledger records two entries (out of src, in to dst) for the moved qty; remainder stays at source; balances sum unchanged | Integration | 06 |
| **S09** | **Failure mid multi-entry posting** | Whole document rolls back atomically; no half-posted ledger; balance unchanged | Integration (transaction) | 04 |
| **S10** | **Reverse a posted document** | Original entries immutable; a correcting/reversing document created with negated entries; balance returns to prior state | Integration + Domain | 04 |
| **S11** | **Blind count** | Counter cannot see system qty; count creates a variance vs system on close | API functional + Domain | 08 |
| **S12** | **Variance over approval threshold** | Adjustment requires approval before it posts to the ledger; below threshold auto-posts (per config) | Application (approval) | 08 |
| **S13** | Warehouse A user **blocked from warehouse B** data | 403/empty; no leakage via list, get, or query filters | Tenant Isolation (warehouse scope) | 02/03 |
| **S14** | Org A **blocked from Org B** data | 403/404; global query filter prevents cross-org read/write on every endpoint | Tenant Isolation (org scope) | 02 |
| **S15** | **Network drop after mobile submit** (server processed, client never got ack) | Server state consistent (one effect); client-side retry safe because op is idempotent | Idempotency (client-perspective) | 05/07 |
| **S16** | **Resubmit after reconnect** | Same idempotency key ⇒ original result returned, no duplicate movement | Idempotency | 05/07 |
| **S17** | **Webhook/outbox failure + retry** | Outbox message retried with backoff; delivered at-least-once; consumer dedupes; no lost external event | Integration (outbox) | 09 |
| **S18** | **Rebuild balance from ledger** | Drop/clear Stock Balance projection, replay ledger → identical balances to pre-rebuild | Integration (rebuild) | 04 |
| **S19** | **Reconcile stock balance vs ledger** | Reconciliation job reports zero divergence on healthy data; detects an injected divergence | Integration (reconcile) | 04 |
| **S20** | **Import file with valid + invalid rows** | Valid rows applied, invalid rows rejected with per-row errors; import is transactional-per-row or all-or-nothing per policy; report returned | API functional + Application | 09 |

---

## 7. Per-phase test focus (what the gate expects present & green)

| Phase | Test emphasis added this phase |
|-------|-------------------------------|
| 01 Bootstrap | Architecture tests (layering) green; a trivial API functional test through WebApplicationFactory; migration-from-empty works. |
| 02 Identity/Orgs/Security | Authorization tests per endpoint; **S13, S14** tenant isolation. |
| 03 Catalog & Topology | Domain unit for item master/UOM; DB constraint tests (unique codes, filtered indexes). |
| 04 Inventory Ledger (**critical**) | **S01, S03, S09, S10, S18, S19**; concurrency, idempotency, reversal, rebuild, reconcile — the special gate (see QUALITY_GATES.md). |
| 05 Inbound/Putaway | **S01, S02, S15, S16**; receipt idempotency, ASN dup handling. |
| 06 Internal Ops | **S08** partial transfer; movement atomicity. |
| 07 Outbound | **S03, S05, S06, S07, S15, S16**; FEFO, expired/quarantine blocks, reservation concurrency. |
| 08 Returns/Quality/Trace | **S04, S06, S07, S11, S12**; serial concurrency, blind count, variance approval, traceability chain. |
| 09 Replen/Reporting/Integrations | **S17, S20**; outbox retry, import partial-valid; reporting query correctness. |
| 10 API Hardening/RC | Contract tests, full security suite, load + performance baselines. |
| 11 Consumer apps | E2E across API; smoke for client happy-paths (no full client test matrix — see BACKLOG). |
| 12 Deploy/Pilot | Backup/restore rehearsal test; post-deploy smoke; rollback drill. |

---

## 8. What we deliberately do NOT test (yet)

Per YAGNI and BACKLOG deferrals: full client UI automation matrices (WPF/MAUI/Blazor), advanced picking algorithms (wave/zone), robotics, and multi-DB-provider exhaustive parity beyond a smoke subset on SQL Server. These are logged in BACKLOG.md with a target phase, not silently dropped.
