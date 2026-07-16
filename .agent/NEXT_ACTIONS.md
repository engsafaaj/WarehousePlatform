# Next Actions

Immediate, ordered next steps. This is **PHASE-06** — do not start without an explicit instruction.

## Carry-over (small)
- Aspire AppHost (Docker env); verify the 3 Docker-gated tests run on CI.
- Deferred: ASN (inbound), item PATCH/DELETE, category delete rules, warehouse PATCH, org/user PATCH, service-client rotation, ETag/If-Match on balance reads, negative-stock policy toggle, posting/rebuild benchmark, async import jobs + Excel export.

## PHASE-06 — Internal Operations
1. **Relocation** (move within a warehouse) and **warehouse transfer** (multi-step: request → approve → post → receive) — the transfer-out issues, transfer-in receives, via `MovementEngine` (Move / Issue+Receipt across warehouses).
2. **Reservation / allocation** flows for internal consumption (build on the PHASE-04 reservation engine).
3. **Replenishment** (basic suggestions), **stock blocking/unblocking**, **status changes**, **scrap** (issue to a scrap reason).
4. **Cycle count** & **physical inventory**: count entry, blind count, variance, adjustments with approval thresholds; adjustments post through the engine (Adjust / Issue).
5. Approvals workflow (Draft/Submitted/Approved/Posted/Reversed) with value/quantity thresholds and separation of duties.
6. Permissions (internalops.*), warehouse scope, tenant isolation, OpenAPI, tests.

## Reminders
- One phase per session. Tests with code. New tenant entity ⇒ `ITenantOwned`. Guid keys `ValueGeneratedNever`.
- **All stock changes go through `MovementEngine`** (idempotency + concurrency + immutable ledger). Wrap multi-step postings in a DB transaction for atomicity (see `InboundService`).
- Run tests with `dotnet run --project <test-project>`. Update all memory files + CHANGELOG at session end.
