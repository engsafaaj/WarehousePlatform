# Current Phase

## PHASE-05 — Inbound & Putaway — **COMPLETE (with Docker caveats)**

The receiving side of the warehouse is live, posting entirely through the movement engine.

### What was built
- **Inbound module**: `ExpectedReceipt` (+ lines with tolerance), `GoodsReceipt` (+ lines, Draft/Posted/Reversed), `PutawayTask` (suggest-then-confirm).
- **`InboundService`** (in Persistence): posts every stock change through `MovementEngine`. Receipt posting is **atomic** (one DB transaction wrapping per-line engine calls) and **idempotent** (document `Posted` status + per-line idempotency keys `receipt:{id}:line:{lineId}`). Reversal reverses Quarantine before Receipt (correct order). Putaway completion posts a `Move`.
- **Receiving**: full / partial (accumulates `ReceivedQty` on the expected line) / **blind** (no expected doc); **per-line tolerance** with a distinct elevated `inbound.receive.tolerance.override` permission; lot/serial/expiry capture (validated by the ledger); **inspection routing** posts Receipt then Quarantine so stock is **Quarantined, not Available**.
- **Labels**: label payloads generated from receipt lines (hardware out of scope). **Putaway**: rule-based location suggestion (first receivable storage/pick location, pluggable) + completion move.
- **Tracking-flag lock enforced**: the catalog tracking-flags endpoint now rejects (409) once the item has any inventory transaction.
- Extended `MovementEngine` reversal to handle Quarantine/Block/Move. New EF migration (5 tables). ADR-0009. 7 inbound permissions.

### Evidence
- `dotnet build -warnaserror` → **0 warnings, 0 errors**.
- Tests → **88 passed, 3 skipped, 0 failed** (unit 19, architecture 6, integration 63 + 3 Docker-gated skips). Inbound coverage: full receipt posts to ledger + creates putaway task + updates expected line; idempotent post (one set of entries); inspection routing → Quarantined not Available; blind receipt; lot + serial capture; reversal restores balance + marks Reversed; putaway suggests storage + moves stock dock→storage; org isolation (can't post another org's receipt); tolerance band (unit theory); over-tolerance HTTP flow (400 without override, 201 with override); warehouse-scope 403.

### Quality Gate — PASSED (Docker-gated inventory items validated on CI)
- [x] All receipts post through the movement engine (no direct balance writes). [x] Tolerance, blind receiving, lot/serial/expiry capture correct and tested. [x] Idempotent posting + reversal verified. [x] Quarantine routing yields non-available stock. [x] Putaway suggestions + completion move stock. [x] Warehouse/org scoping; build clean; suite green; migration DDL verified.

Deviations in [STATE.yaml](STATE.yaml) and [ADR-0009](../docs/decisions/ADR-0009-inbound-putaway.md).

---

## Next phase: PHASE-06 — Internal Operations (NOT started)
Do not begin without an explicit instruction. Relocation, warehouse transfer (multi-step), reservation/allocation, replenishment, blocking, status changes, scrap, cycle count, physical inventory, adjustments & approvals — all posting through `MovementEngine`. Plan: [docs/phases/PHASE-06.md](../docs/phases/PHASE-06.md). First actions in [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md).
