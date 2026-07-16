# ADR-0012 — Returns, quality disposition, and ledger-derived traceability

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0004 / ADR-0008 (inventory ledger), ADR-0009 (quarantine routing), ADR-0011 (outbound)

## Context
PHASE-08 closes the loop: returns (customer/internal/supplier) with optional RMA, quality inspection with
sampling/acceptance, disposition (restock/quarantine/scrap/return-to-supplier/rework), quarantine release and
rework, and full traceability (backward/forward trace, recall simulation, expiry controls) — all through
`MovementEngine`, with reversals that preserve the trace chain.

## Decisions

1. **Returns land Quarantined and disposition posts through the engine.** Receiving a return posts, per line,
   a `Receipt` into the returns location then a `Quarantine` (`DocumentType="Return"`), so returned stock is
   Quarantined pending inspection (mirrors PHASE-05 inspection routing). Disposition (`DocumentType=
   "Disposition"`): **restock** = `ReleaseQuarantine`; **scrap** / **return-to-supplier** = `ReleaseQuarantine`
   then `Issue` out; **rework** = create a `ReworkOrder` (stock stays Quarantined); **quarantine** = no
   movement. Posting is atomic + idempotent.

2. **Quality: sampling plan → inspect → accept/reject.** A `SamplingPlan` sets sample size and acceptance
   number; a `QualityOrder` records defects found on inspect. **Accept** is allowed only when defects are
   within the acceptance number and posts a `ReleaseQuarantine` (Quarantined → Available); **reject** keeps
   the stock Quarantined. Rework completion posts a `ReleaseQuarantine` back to Available.

3. **Serial return safety comes from the engine.** Receiving a serial return calls `Receipt`, and the ledger's
   `SerialUnit.Receive` already rejects a serial that is not `Issued` (`inventory.serial_already_on_hand`) —
   so a serial that was never shipped cannot be restocked. No new guard needed.

4. **Traceability is computed over the immutable ledger — no denormalized trace store.** Every
   `InventoryTransaction` already carries `DocumentType`/`DocumentId`, lot/serial, from/to location,
   `OccurredAtUtc` and `ReversesTransactionId`. **Backward trace** returns the lot/serial's `Receipt` entries
   (origin); **forward trace** returns its `Issue` entries (destinations); **recall simulation** is a
   read-only report of downstream `Dispatch` issues + remaining on-hand (changes nothing); **expiry controls**
   query lots by expiry window. A materialized read-model is deferred until histories demand it (rebuildable
   from the ledger, consistent with PHASE-04).

5. **Reversal preserves the trace chain.** Return/disposition reversal reverses the document's ledger entries
   via the append-only `engine.ReverseAsync` in reverse-chronological order; originals stay immutable and each
   reversal entry references its original (`ReversesTransactionId`) — no orphaned lot/serial history.

## Consequences
- Returns and quality inherit every ledger guarantee (immutability, idempotency, concurrency, non-negativity).
- Traceability needs no extra write path — it falls out of the movement discipline enforced since PHASE-04.
- Bad stock cannot be restocked without passing inspection (accept gated by acceptance number + permission).

## Deviations from the PHASE-08 plan (§8/§11)
- Modules are `Returns.Domain` and `Quality.Domain` only; services live in `Persistence`.
- **No `dispositions` table** — the disposition is recorded on the return line.
- **No `inspections`/`inspection_results` tables** — folded into `QualityOrder` (sample size, acceptance
  number, defects found, status).
- **No `acceptance_criteria` table** — the acceptance number lives on the `SamplingPlan`.
- **No `recall_simulations` table** — recall is read-only and returned inline (run tracking deferred).
- Quarantine release is a body-based endpoint (`POST /quality/quarantine/release`) rather than a
  `{stockRef}` path.

## Alternatives considered
- **Denormalized trace read-model now**: rejected — the ledger already supports trace queries at current
  scale; add the read-model only when depth demands it (recorded ceiling).
- **Separate inspection/acceptance/disposition tables**: rejected as premature structure (AGENTS.md §5); the
  data is a handful of fields on the quality order / sampling plan / return line.
- **A new serial "cannot restock un-shipped" guard**: unnecessary — the engine's serial receive already
  enforces it.
