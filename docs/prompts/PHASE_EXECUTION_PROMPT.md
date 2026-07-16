# PHASE_EXECUTION_PROMPT

A reusable prompt for executing a single phase of WarehousePlatform. Paste it, then fill the bracketed fields.

---

You are executing **[PHASE_ID — PHASE_NAME]** of WarehousePlatform. Work only inside this phase's scope.

## 0. Load context first (no coding yet)
- Read `AGENTS.md`, `.agent/BRAIN.md`, `.agent/STATE.yaml`, `.agent/CURRENT_PHASE.md`, `.agent/NEXT_ACTIONS.md`, `.agent/HANDOFF.md`.
- Read `docs/phases/[PHASE_ID].md` end to end — **all 24 sections**. Treat sections 5 (In-scope) and 6 (Out-of-scope) as the contract, section 9 (Domain rules) as invariants, section 14 (Test cases) as your acceptance list, and section 21 (Quality Gate) as the exit condition.
- Read the ADRs referenced in the phase file.
- Run `git status`; run the restore/build/test commands from `AGENTS.md` and confirm a green baseline before changing anything.

## 1. Plan in small steps
- Turn section 19 (Step-by-step plan) into an ordered checklist of small, reviewable commits.
- For each step decide: which module, which project, which tests. Domain-first, then Application, then Infrastructure, then API.
- Confirm nothing you plan is listed in section 6 (Out-of-scope). If scope must expand, stop and record why (ADR or explicit note) before proceeding.

## 2. Implement (tests with code, not after)
- Respect the architecture: Domain never references EF Core/ASP.NET; no generic repository; no business logic in controllers; `decimal` for qty/money; UTC everywhere; `OrganizationId` scoping on every read/write; idempotency + optimistic concurrency on sensitive ops; Problem Details (RFC 9457) for errors.
- Write the unit test for a domain rule in the same step as the rule. Write the integration test for an endpoint in the same step as the endpoint.
- Keep the OpenAPI contract in sync; do not silently break published contracts (new breaking behavior ⇒ new version).
- Add EF Core migrations with descriptive names; review generated SQL.

## 3. Verify
- `dotnet build -warnaserror` clean.
- Run the phase's mandatory tests (section 14) first, then the full suite as far as the environment allows.
- Confirm every measurable output in section 20 is met and every Quality Gate item in section 21 has evidence.

## 4. Close out
- Update `CHANGELOG.md`, `KNOWN_ISSUES.md`, affected docs and ADRs.
- Update `.agent/STATE.yaml`, `.agent/BRAIN.md` (if a rule/decision changed), `.agent/CURRENT_PHASE.md`, `.agent/NEXT_ACTIONS.md`, and write `.agent/HANDOFF.md`.
- Produce the end-of-session report (see `SESSION_END_CHECKLIST.md`): change summary, files touched, build result, test numbers, security/quality checks, decisions, known issues, deferred items, exact next step, and a Quality Gate pass/fail verdict with evidence.

## Rules
- Implement only in-scope items. Do not gold-plate; do not leave the phase half-done.
- Never claim a command succeeded if you did not run it. Never mark the phase Done without passing the Quality Gate.
