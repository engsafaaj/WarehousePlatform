# BUG_FIX_PROMPT

Fix a bug in WarehousePlatform. Fix the **root cause**, once, where all callers route through — not the symptom on the one path the report names.

## 1. Reproduce first
- Restate the reported symptom precisely. Identify the affected module and phase.
- Write a **failing test that reproduces the bug** before touching production code. If you cannot reproduce it, keep investigating — do not "fix" by guessing.

## 2. Find the real source
- `grep` every caller of the function/method you suspect. A bug that shows on one path often has sibling callers with the same defect.
- Trace the actual flow end to end: request → controller/handler → application → domain → persistence. Confirm where the invariant is actually violated.
- Decide the single shared location where a guard/fix covers all callers. One guard in the shared function beats a guard duplicated in every caller.

## 3. Fix
- Smallest correct diff at the root cause. No refactor beyond what the fix needs; no new abstraction "while I'm here".
- Preserve the invariants: `decimal` for qty/money, UTC, `OrganizationId` scoping, idempotency and optimistic concurrency on sensitive ops, Domain purity, Problem Details for errors.
- If the correct fix would break the OpenAPI contract, stop — that needs a versioning decision/ADR, not a silent change.

## 4. Prove and guard
- The reproduction test now passes. Add it (or a tightened version) as a **regression test** so the bug cannot return.
- Run the affected module's tests, then the full suite as far as the environment allows.
- `dotnet build -warnaserror` clean.

## 5. Record
- Update `CHANGELOG.md` (Fixed).
- Update `KNOWN_ISSUES.md`: move the item to resolved, or if you only mitigated it, describe the residual risk and the real fix.
- If a rule/decision changed, update `.agent/BRAIN.md`; update `.agent/STATE.yaml` and `.agent/HANDOFF.md`.

## Rules
- Respect scope: fix the bug, do not expand into unrelated cleanup.
- Never claim a command/test passed if you did not run it.
- A fix without a regression test is not done.
