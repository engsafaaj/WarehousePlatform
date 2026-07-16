# WarehousePlatform — Quality Gates

Status: PHASE-00 baseline. Date: 2026-07-16. Owner: QA lead / Principal Architect.

A gate is a hard stop. **No phase advances before its gate passes.** One phase per session. Gates are checklists you can mechanically verify, each with a one-line rationale so nobody argues about intent.

---

## 1. General per-phase Quality Gate

Applies at the end of every phase (PHASE-01 … PHASE-13).

| ✔ | Check | Rationale |
|---|-------|-----------|
| ☐ | **Builds successfully** in Release | can't ship what won't compile. |
| ☐ | **No compiler errors** | baseline sanity. |
| ☐ | **No new undocumented warnings** (warnings baseline unchanged or additions documented) | warnings rot into bugs; new noise hides real signals. |
| ☐ | **Related tests pass** (the tests for what this phase changed) | the change does what it claims. |
| ☐ | **Full possible test suite passes** (everything runnable: unit + integration + arch + API) | no regression elsewhere. |
| ☐ | **Migrations apply & run from an empty DB** | fresh deploy / new customer must work; tested in CI. |
| ☐ | **OpenAPI updated** and validated; contract diff reviewed | API-First: the contract is the product. |
| ☐ | **Breaking changes documented** (and versioned per ADR-0005) | consumers must not be surprised. |
| ☐ | **Authorization / permissions checked** for new endpoints (authz tests present) | every new surface is a new attack surface. |
| ☐ | **Memory / project-brain files updated** (this docs set, phase notes, decisions) | solo-maintainer continuity; next session starts informed. |
| ☐ | **No secrets in repo** (secret scan clean) | leak = incident. |
| ☐ | **Clear handoff** written (what was done, what's next, open questions) | one phase per session; the next session must self-start. |
| ☐ | **Outputs matched to phase requirements** (traceability updated, REQ→status) | we built what the phase asked, not what was fun. |

---

## 2. SPECIAL gate — Inventory Ledger (PHASE-04, most critical)

In addition to the general gate. PHASE-04 does **not** pass unless every item below is a green automated test. This is the heart of the platform (ADR-0004).

| ✔ | Check | Backing scenario | Rationale |
|---|-------|------------------|-----------|
| ☐ | **Concurrency test passes** — two parallel ops on same aggregate, no lost update, no oversell | S03 | warehouses are concurrent by nature. |
| ☐ | **Idempotency test passes** — same key ⇒ one effect, replay returns original | S01 | retries/mobile drops must not double-post. |
| ☐ | **Reversal test passes** — posted entries immutable; correction via reversing document | S10 | append-only ledger; no edit/delete of history. |
| ☐ | **Negative-stock test passes** — balance cannot go below zero by default; blocked with Problem Details | S03-adjacent | phantom/negative inventory is corruption. |
| ☐ | **Balance-rebuild-from-ledger test passes** — clear projection, replay ledger, identical balances | S18 | balance is a projection, ledger is truth. |
| ☐ | **Ledger↔balance reconciliation test passes** — zero divergence on healthy data; detects injected divergence | S19 | drift detection is a first-class feature. |
| ☐ | **Lots test passes** — lot-tracked movements + FEFO ordering correct | S05 | expiry-driven allocation must be exact. |
| ☐ | **Serials test passes** — serial uniqueness, single-consume, concurrent-confirm rejection | S04 | a serial exists in exactly one place. |
| ☐ | **Org / warehouse isolation test passes** — no cross-tenant read/write on ledger or balance | S13, S14 | tenant leak on inventory is catastrophic. |

Rationale (whole gate): the ledger is the single source of truth for money-adjacent stock. A bug here silently corrupts every downstream module. We would rather block the phase than ship a ledger we don't trust.

---

## 3. DEPLOYMENT gate (Staging→Prod, PHASE-12 and every prod release)

In addition to the general gate. All must be true before production traffic.

| ✔ | Check | Rationale |
|---|-------|-----------|
| ☐ | **Prod config has no secrets** in image/repo; all from secret store | leak prevention. |
| ☐ | **TLS on** at the edge (Nginx/proxy) | no plaintext auth tokens / data in transit. |
| ☐ | **Health checks work** (`/health/live`, `/health/ready`) and gate traffic | don't route to a broken instance. |
| ☐ | **Logs / metrics / traces work** (OTLP flowing, correlation ids present) | you can't operate what you can't see. |
| ☐ | **Backup taken** before deploy | rollback safety net. |
| ☐ | **Restore tested** (rehearsed, not first-attempted in incident) | a backup unproven is not a backup. |
| ☐ | **Rollback documented** for this release (previous tag known, compensation plan) | fast recovery. |
| ☐ | **Smoke tests pass** post-deploy | the live instance actually serves. |
| ☐ | **Migrations controlled** (ran as discrete job, from-empty verified, not startup-auto) | no replica migration race; reviewable. |
| ☐ | **Container images scanned** (no high/critical CVE) + SBOM attached | supply-chain hygiene. |
| ☐ | **Release notes complete** (changes, breaking changes, migration/rollback steps) | operability + audit. |

---

## 4. Definition of Done

### Task-level DoD
A single task (a use case, an endpoint, a fix) is Done when:
- Code compiles, formatted, no new warnings.
- Tests written **with** the code (per TEST_STRATEGY R1): domain/application unit + integration where it touches I/O; the relevant mandatory scenario (if any) is covered.
- Authorization enforced and tested for any new endpoint.
- OpenAPI reflects any contract change; breaking change flagged.
- No secret introduced; no new dependency without a justification entry (DEPENDENCIES.md).
- Traceability matrix row updated (REQ→status).
- Merged behind a green pipeline.

### Phase-level DoD
A phase is Done when:
- Every task in the phase meets task-level DoD.
- The **General per-phase gate** passes (and the **special gate** if PHASE-04, or the **deployment gate** if a release phase).
- Project-brain/docs updated: risks re-reviewed, assumptions re-checked, known issues logged, backlog updated with anything deferred.
- A written handoff exists: what shipped, what's deferred and why, open questions, next-phase entry point.
- Full runnable test suite green in CI, including migration-from-empty.

If any box is unchecked, the phase is **not** done — regardless of calendar pressure.
