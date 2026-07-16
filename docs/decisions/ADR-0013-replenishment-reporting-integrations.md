# ADR-0013 — Replenishment suggestions, reporting read-models, and the outbox/webhook integration path

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0004/0008 (ledger), ADR-0006 (tenancy), AGENTS.md §7 (Outbox)

## Context
PHASE-09 adds intelligence and connectivity: reorder rules + replenishment/transfer suggestions, operational
reports/KPIs, background exports, the Outbox pattern with signed webhooks, integration clients and an import
framework. The Outbox/webhooks are genuinely new architecture (AGENTS.md §5 forbids a reflex event bus), so
this ADR records the shape.

## Decisions

1. **Suggestions are recommendations only — never auto-orders.** A `ReorderRule` (min/max, safety stock,
   reorder point, reorder qty, lead time) per item/warehouse drives read-only suggestions: a replenishment
   suggestion fires when `available <= reorderPoint` (suggest `reorderQty`, capped at max); a transfer/
   rebalance suggestion recommends moving surplus (`> max`) to a deficit (`< min`) warehouse. Suggestions are
   **computed on demand**, not persisted — they are ephemeral recommendations, so there are no
   `replenishment_suggestions`/`transfer_suggestions` tables. No suggestion creates a PO or moves stock.
   (This supersedes the PHASE-06 basic min-threshold generator.)

2. **Reports are read-only queries over the ledger + balance projection; they reconcile with it.** The stock
   card, movement/receipts/issues reports, below-min, and the dashboard summary read the immutable ledger and
   `stock_balances` directly (org-scoped, capped at 500 rows). A stock card's ledger net equals the
   projection's on-hand — tested. **Materialized read-models are deferred** until history depth demands them
   (rebuildable from the ledger, consistent with PHASE-04). Heavy KPI report definitions are computed from the
   same primitives when needed.

3. **Exports are CSV-injection-safe and permissioned; background running is runtime-gated.** Export uses the
   existing `Csv` helper (OWASP formula-injection escaping) and `reporting.export` permission, org-scoped. The
   endpoint currently runs synchronously; the background job runner + downloadable expiring artifacts are a
   hosted-service concern (runtime-gated, documented).

4. **Outbox + signed webhooks.** `OutboxMessage` is written in the same transaction as the domain change and
   dispatched **at-least-once**: `DispatchPendingAsync` finds active subscriptions that want the event and
   creates one `WebhookDelivery` per subscription with an **HMAC-SHA256 signature** over `"{timestamp}.{body}"`
   (`WebhookSigner`). A dispatched message is not re-processed (idempotent). Attempts are capped, after which
   the message/delivery is **dead-lettered** (`RecordAttempt`). The actual HTTP send + retry/backoff worker is
   a hosted `BackgroundService` (runtime-gated); the domain models the attempt/dead-letter lifecycle and the
   dispatcher prepares signed deliveries.

5. **SSRF protection on outbound URLs.** `OutboundUrlGuard` requires http(s) and rejects loopback, private
   (10/8, 172.16/12, 192.168/16), and link-local (169.254/16, incl. the cloud metadata endpoint) hosts before
   a webhook is created. DNS-rebinding-resistant resolution is a deployment/egress concern (documented). Per
   AGENTS.md §8, webhook secrets are never logged; at-rest column encryption is a deployment/DB concern.

## Consequences
- Suggestions and reports add no write path to the ledger — they read the discipline enforced since PHASE-04.
- The outbox gives reliable, signed, at-least-once external eventing without a message broker.
- Traceability/expiry primitives from PHASE-08 (`QualityService`) are reused by reporting rather than
  duplicated.

## Deviations from the PHASE-09 plan (§8/§11)
- Modules are `Replenishment.Domain` + `Integrations.Domain` (Domain-only); reporting is a service (no
  entities); services live in `Persistence`.
- **No `replenishment_suggestions`/`transfer_suggestions`/`report_definitions`/`integration_endpoints`/
  `import_jobs`/`export_jobs` tables** — suggestions and reports are computed; exports run synchronously; the
  generalized import framework and integration-endpoint registry are deferred (PHASE-03 catalog import stands).
- Hosted background workers (outbox dispatcher loop, webhook delivery, export job runner) are runtime-gated —
  the dispatch/sign logic ships and is tested; the HTTP send loop is a deployment concern (like the 3
  Docker-gated tests).

## Alternatives considered
- **Persisted suggestion tables**: rejected — suggestions are ephemeral, recomputed cheaply; persisting them
  invites staleness. Add a snapshot table only if an approval workflow over suggestions is introduced.
- **A message broker / MediatR event bus**: rejected (AGENTS.md §5). The transactional outbox + a poll
  dispatcher is the minimal reliable mechanism.
- **Materialized report views now**: rejected — premature; the indexed ledger serves current scale, and the
  views are rebuildable when needed.
