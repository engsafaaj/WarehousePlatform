# Handoff

**From:** Session 006 (PHASE-05, 2026-07-16) → **To:** next agent/developer

## State in one line
Receiving and putaway are live and post entirely through the movement engine. Next is **PHASE-06 (Internal Operations)**.

## What you are inheriting (on top of PHASE-04)
- `Inbound.Domain`: `ExpectedReceipt` (+lines/tolerance), `GoodsReceipt` (+lines), `PutawayTask`.
- `WarehousePlatform.Persistence.Inbound.InboundService`: `PostReceiptAsync` (atomic + idempotent, via the engine), `ReverseReceiptAsync`, `SuggestPutawayLocationAsync`, `CompletePutawayAsync`.
- Endpoints under `/api/v1/inbound/*` (expected-receipts, receipts, putaway) — permission-guarded, warehouse-scoped, Idempotency-Key on post/complete.
- `MovementEngine` reversal now covers Quarantine/Block/Move. Migration `Inbound_Putaway` (5 tables). ADR-0009.
- The **tracking-flag lock** is enforced: `POST /items/{id}/tracking-flags` returns 409 once the item has any inventory transaction.

## The pattern to follow for PHASE-06
- **Every stock change goes through `MovementEngine`.** For multi-step operations, wrap the per-line engine calls in a DB transaction for atomicity and use per-line idempotency keys — copy `InboundService.PostReceiptAsync`.
- Warehouse transfers: transfer-out = `Issue` (or `Move` within a warehouse), transfer-in = `Receipt`; multi-step transfer is request → approve → post → receive.
- Adjustments/counts post `Adjust` / `Issue` movements with a reason; approvals gate posting.
- **Watch the enum-as-string ordering gotcha**: movement types are stored as strings, so `OrderBy(MovementType)` sorts alphabetically, not by enum value — order explicitly when sequence matters (e.g. reverse status-shifts before receipts).

## How to build & test
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```
Solution-level `dotnet test` mis-discovers under MTP — run projects individually (KI-002). The `InventoryEngineHarness` (with `SeedInboundAsync` + `Inbound(...)`) is the fast way to test engine/service flows on SQLite.

## Caveats / not done
- Docker unavailable locally: **3 tests skip** (live migration-apply, real-parallel reservation, DB-trigger immutability) — they run on CI.
- ASN deferred; putaway suggestion is a simple rule; approvals workflow arrives in PHASE-06. See NEXT_ACTIONS.

## Your first move
1. Run the session-start sequence in [AGENTS.md](../AGENTS.md) §2; confirm build + tests green.
2. If instructed, execute **PHASE-06** only. Plan: [docs/phases/PHASE-06.md](../docs/phases/PHASE-06.md).
