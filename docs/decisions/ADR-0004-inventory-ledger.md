# ADR-0004 — Inventory Ledger: Immutable Append-Only Source of Truth + Stock Balance Projection

- Status: **Accepted**
- Date: 2026-07-16
- Deciders: Principal Architect
- Related: ADR-0001, ADR-0002, QUALITY_GATES §2 (special gate), RISKS R-01/R-02/R-03/R-16/R-18, ASSUMPTIONS A-06/A-08/A-09, TEST_STRATEGY S01–S20
- **This is the most important ADR in the platform.** The ledger is money-adjacent; a bug here silently corrupts every downstream module.

## Context

Inventory is the core asset. A naive design stores a mutable `Quantity` column per item/location and updates it on every movement. This is catastrophic: it loses history, races under concurrency (lost updates, oversell), can't explain *why* a balance is what it is, can't be audited, and can't be rebuilt if it drifts. Warehouses are inherently concurrent (many workers, mobile devices, retries, network drops), so correctness under concurrency and retries is non-negotiable.

We need: exact quantities (`decimal`), full auditability, concurrency safety, idempotent posting (retries must not double-count), lot/serial/expiry dimensions, tenant isolation, and the ability to **rebuild** and **reconcile** balances.

## Decision

### 1. Two structures
- **Inventory Ledger** — an **immutable, append-only** table. It is the single source of truth. Every stock change is one or more ledger entries. Nothing is ever updated or deleted.
- **Stock Balance** — a **projection** derived from the ledger (current on-hand per item/location/state/lot/serial). It is a cache for fast reads; it can always be **rebuilt** from the ledger and **reconciled** against it.

**There is no bare mutable `Quantity` field as a source of truth.** Balance is derived, never authoritative.

### 2. Ledger entry — essential fields
| Field | Notes |
|-------|-------|
| `LedgerEntryId` | surrogate PK |
| `OrganizationId` | tenant scope (query-filtered; isolation-tested S14) |
| `WarehouseId`, `LocationId` | topology scope (isolation-tested S13) |
| `ItemId` | catalog reference |
| `LotId?` | when lot-tracked (nullable) |
| `SerialId?` | when serial-tracked (nullable) |
| `StockState` | Available / Reserved / Quarantine(Blocked) / Damaged |
| `QuantityDelta` | `numeric(18,4)`, signed (+in / −out); base UOM |
| `UnitCost?` | `numeric(18,6)` when valuation applies |
| `MovementType` | Receipt, Issue, TransferIn, TransferOut, AdjustmentIn, AdjustmentOut, Reservation, ReservationRelease, Reversal, CountVariance, ... |
| `DocumentType` + `DocumentId` + `DocumentLineId` | the posting document (receipt/pick/transfer/etc.) |
| `IdempotencyKey` | for the posting operation (unique per op) |
| `ReversalOfEntryId?` | set when this entry reverses a prior one |
| `BusinessUniqueRef?` | e.g. ASN line — unique constraint prevents duplicate business posting (S02) |
| `OccurredAtUtc`, `PostedAtUtc` | UTC (ASSUMPTIONS A-07) |
| `PostedByUserId` / `PostedByClientId` | audit |
| `CorrelationId` | trace linkage |

### 3. Invariants
- **Append-only:** no UPDATE/DELETE on posted entries — no domain method, no repository method, no API route exists to mutate them. Enforced by domain design + ArchUnitNET (R-16).
- **Balanced movements:** transfers post as paired entries (TransferOut + TransferIn) in one transaction; totals are conserved (S08).
- **Atomic posting:** a multi-entry document posts entirely or not at all (single DB transaction). Failure mid-post rolls back completely (S09).
- **No negative stock by default:** projected Available balance may not go below zero; a posting that would violate this is rejected with Problem Details (RFC 9457). Configurable, audited exception only if a business requires it (ASSUMPTIONS A-08).
- **Immutability of posted documents:** corrections happen via reversal only (see §5), never by editing (ASSUMPTIONS A-09).

### 4. Idempotency
- Sensitive posting operations carry an **Idempotency-Key**. The key is persisted with a unique constraint; a replay with the same key returns the **original** result and posts **nothing new** (S01, S15, S16).
- A different key with a duplicate `BusinessUniqueRef` is rejected by a unique constraint (S02) — protects against genuine duplicate business documents.
- This makes mobile retries / network drops safe: the client can resubmit freely.

### 5. Corrections via reversal
- A posted entry is never edited. To correct, post a **Reversal** entry (negated delta) referencing `ReversalOfEntryId`, and/or a correcting document. History is preserved; the audit trail shows the mistake and the fix (S10).

### 6. Concurrency
- **Optimistic concurrency** on the balance projection and on aggregates (row version / `xmin`, surfaced as ETag). Two workers racing for the last unit: one commits, the other gets a concurrency conflict → 409 / retry; **no oversell, balance never negative** (S03).
- Serial confirmation races resolve to one winner; a serial is consumed exactly once (S04).
- The ledger insert + balance update happen in one transaction so they cannot diverge within a single operation.

### 7. Reconciliation & rebuild
- **Rebuild:** clear the Stock Balance projection and replay the ledger → identical balances (S18). The projection is disposable; the ledger is not.
- **Reconcile:** a job recomputes balances from the ledger and compares to the stored projection; healthy data shows **zero divergence**; an injected divergence is detected and alerted (S19). Runs scheduled in production (RISKS R-01).

### 8. External events
- Cross-module/external notifications use the **Outbox**: the outbox row is written in the **same transaction** as the ledger entry, then delivered at-least-once with retry/backoff; consumers dedupe (S17, RISKS R-18). No in-process event bus for external events (ADR-0001).

## Consequences

**Positive**
- Full audit trail; every balance is explainable by replaying its entries.
- Concurrency-safe and retry-safe by construction (the reason the platform can be trusted).
- Balance drift is detectable (reconcile) and recoverable (rebuild).
- Lot/serial/expiry and multi-state (Available/Reserved/Quarantine/Damaged) modeled uniformly as dimensions on entries.

**Negative / cost**
- More storage (every movement is a row) and a projection to maintain — accepted; correctness dominates.
- Reads must use the projection (not scan the ledger) for performance; projection maintenance must be correct (covered by rebuild/reconcile tests).
- Developers must internalize "never mutate a posted entry" — enforced by tests, not just convention.

**Neutral**
- This is *not* full event sourcing of every aggregate — only inventory movements are append-only. Other aggregates use normal state (ADR-0001).

## Alternatives considered

| Alternative | Why not |
|-------------|---------|
| Mutable `Quantity` per item/location | Loses history, races under concurrency, unauditable, unrecoverable on drift. The failure mode this ADR exists to prevent. |
| Full event sourcing of all aggregates | Over-engineered; only inventory benefits from append-only; adds complexity everywhere else (ADR-0001 rejects by default). |
| Ledger without a balance projection | Reads become full ledger scans — too slow for pick/allocation hot paths. |
| Balance as source of truth + ledger as audit log only | Inverts the trust model; balance can't be authoritatively rebuilt; drift becomes unrecoverable. |
| Application-level locking instead of optimistic concurrency | Serializes throughput, doesn't fit a distributed/mobile client base; optimistic + retry scales better. |

This ADR is validated by the **special PHASE-04 quality gate** (QUALITY_GATES §2): concurrency, idempotency, reversal, negative-stock, rebuild, reconcile, lots, serials, and isolation tests must all be green before PHASE-04 passes.
