# WarehousePlatform — Known Issues Log

Status: PHASE-00. Date: 2026-07-16. Owner: Maintainer.

This log tracks confirmed defects and accepted limitations. **No production code exists yet**, so there are no bugs to record. The template below is the standard format; issues will be logged from PHASE-01 onward as code lands.

Severity: **Blocker** (gate-stopping) · **High** · **Medium** · **Low** · **Trivial**.
Status: **Open** · **Investigating** · **Fix In Progress** · **Fixed** · **Won't Fix** · **Deferred** (→ link BACKLOG).

---

## Template (copy per issue)

```
### KI-000 — <short title>
- Severity: <Blocker|High|Medium|Low|Trivial>
- Area: <module / cross-cutting / infra>
- Discovered: <YYYY-MM-DD>
- Related phase: <PHASE-xx>
- Description: <what happens, observed vs expected, repro steps>
- Workaround: <if any>
- Related: <REQ-*, scenario S*, PR/commit, RISK id>
- Status: <Open|Investigating|Fix In Progress|Fixed|Won't Fix|Deferred>
```

Table view (kept in sync with entries above):

| ID | Title | Severity | Area | Discovered | Phase | Status |
|----|-------|----------|------|-----------|-------|--------|
| KI-000 | (template — not a real issue) | — | — | — | — | — |

---

## Current entries

### KI-001 — No code yet; issue tracking begins PHASE-01
- Severity: Trivial
- Area: project / process
- Discovered: 2026-07-16
- Related phase: PHASE-00
- Description: PHASE-00 is discovery/planning only. Placeholder confirming the log format.
- Status: Fixed (closed — real issues now logged below from PHASE-01)

### KI-002 — Solution-level `dotnet test` mis-discovers under Microsoft Testing Platform
- Severity: Low
- Area: cross-cutting / test tooling
- Discovered: 2026-07-16
- Related phase: PHASE-01
- Description: xUnit v3 runs on the Microsoft Testing Platform (`xunit.v3.mtp-v2`). Running `dotnet test` at the solution level reports "Zero tests ran" even though tests exist and pass. Running each test project directly (its MTP executable, or `dotnet run --project <test-project>`) discovers and runs them correctly.
- Workaround: Run test projects individually via `dotnet run --project <test-project>`. CI does this per project. AGENTS.md documents the command.
- Related: PHASE-01 test outputs (11 unit + 3 arch + 5 integration).
- Status: Won't Fix (accepted MTP behaviour; documented workaround)

### KI-003 — Testcontainers migration test skips locally (no Docker)
- Severity: Low
- Area: infra / integration tests
- Discovered: 2026-07-16
- Related phase: PHASE-01
- Description: `DatabaseMigrationTests` starts a real PostgreSQL 18 container to prove the baseline migration applies from an empty database. Docker is unavailable on the current dev machine, so the test self-skips (it does NOT silently pass). Migration DDL was instead verified via `dotnet ef migrations script --idempotent`.
- Workaround: Runs on CI (ubuntu-latest ships Docker). Verify it actually runs (not skips) on the first CI run.
- Related: scenario S18/S19 groundwork; PHASE-01 Quality Gate.
- Status: Deferred (validated on CI) → see NEXT_ACTIONS carry-over

### KI-004 — Aspire AppHost deferred (Docker unavailable locally)
- Severity: Low
- Area: infra / dev orchestration
- Discovered: 2026-07-16
- Related phase: PHASE-01
- Description: PHASE-01 scope listed an Aspire 13.x AppHost orchestrating Postgres + API + otel dashboard. It requires Docker (absent locally) and is dev-orchestration only — not a runtime dependency of the API, which runs standalone against a connection string. So it did not block the phase.
- Workaround: Run the API directly with a Postgres connection string / user-secrets. Add the AppHost in a Docker-capable environment.
- Related: docs/ARCHITECTURE.md (Aspire section), NEXT_ACTIONS carry-over.
- Status: Deferred → BACKLOG

| ID | Title | Severity | Area | Discovered | Phase | Status |
|----|-------|----------|------|-----------|-------|--------|
| KI-001 | No code yet; tracking begins PHASE-01 | Trivial | process | 2026-07-16 | PHASE-00 | Fixed |
| KI-002 | `dotnet test` mis-discovers under MTP | Low | test tooling | 2026-07-16 | PHASE-01 | Won't Fix |
| KI-003 | Testcontainers migration test skips (no Docker) | Low | integration | 2026-07-16 | PHASE-01 | Deferred |
| KI-004 | Aspire AppHost deferred (no Docker) | Low | dev orchestration | 2026-07-16 | PHASE-01 | Deferred |

---

Review cadence: this log is reviewed at every phase gate. Blockers must be Fixed (or explicitly Deferred with a BACKLOG link and risk acceptance) before a phase passes.
