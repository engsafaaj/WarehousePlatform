# Next Actions

Immediate, ordered next steps. This is **PHASE-05** — do not start without an explicit instruction.

## Carry-over (small)
- Aspire AppHost (Docker env); verify the three Docker-gated tests run on CI (migration-apply, real-parallel reservation, DB-trigger immutability).
- Deferred CRUD niceties (item PATCH/DELETE, category delete rules, warehouse PATCH, org GET/PATCH, user PATCH, service-client rotation).
- Inventory follow-ups: ETag/If-Match headers on balance reads; per-item/warehouse negative-stock policy toggle; signed Adjust (decrease) if needed; performance benchmark of posting + rebuild on a large ledger (record numbers).

## PHASE-05 — Inbound & Putaway
1. **Inbound module**: `ExpectedReceipt` + lines (expected/received/accepted/rejected qty, tolerances), receiving (full/partial), blind-receiving option, lot/serial/expiry capture, quality routing to inspection/quarantine.
2. **Putaway**: putaway tasks, location suggestions (rules), labels; posting & reversal.
3. **Post to the ledger**: receiving/putaway **post through `MovementEngine`** (Receipt / Move movements) with idempotency keys — never write balances directly.
4. **Enforce the tracking-flag lock**: now that movements exist, an item with any transaction must reject tracking-flag changes except via the controlled path (the guard placeholder from PHASE-03/04 becomes a real "has movements?" check).
5. Permissions (inbound.*), warehouse scope, tenant isolation, OpenAPI, tests (partial receipt, tolerances, idempotent posting, reversal, quarantine routing).

## Pending decisions
- Client SDK generator: Kiota vs NSwag (ADR before PHASE-11).
- Self-hosted OIDC issuance via OpenIddict — only if required.

## Reminders
- One phase per session. Tests with code. New tenant entity ⇒ `ITenantOwned`. Guid keys are `ValueGeneratedNever`.
- All stock changes go through `MovementEngine` (idempotency + concurrency + immutable ledger). Run tests with `dotnet run --project <test-project>`. Update all memory files + CHANGELOG at session end.
