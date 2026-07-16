# Next Actions

Immediate, ordered next steps. This is **PHASE-04** — the most critical phase. Do not start without an explicit instruction, and do not shortcut it.

## Carry-over (small)
- Aspire AppHost (Docker env) + verify the Docker-gated `DatabaseMigrationTests` runs on CI.
- Deferred CRUD niceties: item PATCH (details) / DELETE, category delete rules, warehouse PATCH, org GET/PATCH, user PATCH, service-client rotation.
- Import as background jobs (`import_jobs`) + Excel export — deferred to PHASE-09/hardening.

## PHASE-04 — Inventory Ledger & Stock Balance (THE critical phase)
1. **Inventory module**: immutable, append-only `InventoryLedgerEntry` (movement type, reference, item, from/to location, qty + uom + base qty, lot/serial, status before/after, user, UTC time, reason, correlation id, **idempotency key**, org/warehouse, cost impact, reversal link).
2. **Movement engine**: the single API for every stock change (receipt/issue/move/reserve/unreserve/block/unblock/quarantine/release/adjust/reversal), producing balanced ledger entries.
3. **Stock Balance projection**: Available / Reserved / Blocked / Quarantined per (item × location × lot × serial × status × org × warehouse); **rebuildable from the ledger**; a **reconciliation** that reports drift.
4. **Concurrency** (optimistic + row version), **idempotency** (same key ⇒ same result, no double-post), **reversal** (compensating immutable entries), **negative-stock blocked** by default.
5. Lots / serials (unique within scope) / expiration / inventory statuses.
6. **Enforce the tracking-flag lock**: once an item has movements, tracking flags change only via the controlled operation with the "no movements" guard now hard-wired.
7. **Mandatory tests** (the stricter gate): double idempotent receipt; two workers reserve last unit; two workers confirm same serial; FEFO across two lots; negative stock blocked; reverse a posted document; rebuild balance from ledger; reconcile ledger vs balance; lots; serials; org/warehouse isolation.

## Special PHASE-04 Quality Gate (in addition to the general gate)
Concurrency, idempotency, reversal, negative-stock, balance-rebuild, ledger↔balance reconciliation, lots, serials, and org/warehouse isolation tests must all pass. See [docs/QUALITY_GATES.md](../docs/QUALITY_GATES.md) and [docs/phases/PHASE-04.md](../docs/phases/PHASE-04.md).

## Reminders
- One phase per session. Tests with code. New tenant entity ⇒ `ITenantOwned`. Guid keys are `ValueGeneratedNever`.
- Run tests with `dotnet run --project <test-project>`. Update all memory files + CHANGELOG at session end.
