# PHASE-09 — Replenishment, Reporting & Integrations

## 1. Phase name
Replenishment, Reporting & Integrations.

## 2. Goal
Add the intelligence and connectivity layers: reorder rules (min/max, safety stock, reorder point, reorder qty, lead time) producing replenishment and transfer **suggestions (recommendations, not auto-POs)**; operational reports and KPIs; background export jobs (CSV/Excel, permissioned); signed webhooks and the outbox dispatcher; integration clients and an import framework; and dashboard APIs.

## 3. Why it comes in this order
These features consume the full operational dataset from PHASES 04–08 (ledger, movements, returns, quality). Reporting and replenishment need real movement history; integrations/outbox externalize events that only make sense once the domain is complete.

## 4. Prerequisites
PHASES 04–08 complete (ledger + all operational flows). PHASE-02 permissions/scoping. BuildingBlocks Outbox base (from PHASE-01/04).

## 5. In-scope
- **Reorder rules** per item/warehouse: min/max, safety stock, reorder point (ROP), reorder quantity, lead time.
- **Replenishment & transfer suggestions**: recommendations engine (below-min, below-ROP, rebalancing across warehouses) — outputs suggestions, never auto-creates purchase orders.
- **Operational reports & KPIs**: stock card (per item ledger), movement report, near-expiry, slow/dead stock, below-min, counts/variances, receipts/issues/transfers/returns, blocked/damaged, pick accuracy, dock-to-stock, fill rate.
- **Export jobs**: background, CSV/Excel, permissioned, org-scoped.
- **Webhooks**: signed (HMAC), subscription management, delivery/retry.
- **Outbox dispatcher**: reliably publish domain/integration events to external subscribers/webhooks.
- **Integration clients**: outbound HTTP clients (resilient) for external systems.
- **Import framework**: generalized, validated, background (extends PHASE-03 import).
- **Dashboard APIs**: aggregated KPI endpoints for client dashboards.

## 6. Out-of-scope
- Auto-generating purchase/sales orders or procurement workflows.
- BI/data-warehouse, ML forecasting (backlog PHASE-13).
- Specific ERP/accounting connectors beyond a generic client (backlog).

## 7. Affected modules
Replenishment, Reporting, Integrations, Notifications (created/expanded). Reads Inventory (ledger/balances), Inbound/Outbound/Returns/Quality (operational data), Audit. Uses BuildingBlocks Outbox.

## 8. Expected files/projects
- `Modules/Replenishment/{Domain,Application,Infrastructure,Contracts}` — reorder rules, suggestion engine (replenishment + transfer/rebalance).
- `Modules/Reporting/{Application,Infrastructure,Contracts}` — read-models/queries for reports + KPIs, dashboard aggregations, export job runner.
- `Modules/Integrations/{Domain,Application,Infrastructure,Contracts}` — webhook subscriptions, signer, outbox dispatcher (hosted service), integration HTTP clients, import framework.
- `Modules/Notifications` — event → notification hooks (email/webhook stubs).
- Background workers: outbox dispatcher, export job runner, webhook delivery (hosted services).

## 9. Domain rules
- Reorder suggestion = when `available (+ inbound) - reserved <= reorder point`, suggest ordering `reorder qty` (or up to max), factoring safety stock and lead time; **suggestion only**, requires human action.
- Transfer/rebalance suggestion moves surplus from one warehouse to a deficit warehouse; recommendation only.
- Reports are **read-only** over the ledger/read-models; never mutate stock.
- Outbox: events written in the same transaction as the domain change; dispatcher delivers at-least-once with idempotent consumers; failed deliveries retried with backoff and dead-lettered.
- Webhooks signed with a per-subscription secret (HMAC-SHA256 over body + timestamp); receivers verify signature; replay window enforced.
- Export jobs run in the background, are org-scoped, permissioned, and produce downloadable artifacts with expiry.

## 10. Expected API endpoints
- Reorder rules: `GET/PUT /api/v1/replenishment/rules` (per item/warehouse), `GET /api/v1/replenishment/suggestions?type=replenishment|transfer`.
- Reports: `GET /api/v1/reports/stock-card?item=`, `/movements`, `/near-expiry`, `/slow-dead-stock`, `/below-min`, `/count-variances`, `/receipts`, `/issues`, `/transfers`, `/returns`, `/blocked-damaged`, `/pick-accuracy`, `/dock-to-stock`, `/fill-rate` (all filterable, paginated).
- Dashboard: `GET /api/v1/dashboard/summary`, `/kpis`.
- Exports: `POST /api/v1/exports` (report + format), `GET /api/v1/exports/{jobId}`, `GET /api/v1/exports/{jobId}/download`.
- Webhooks: `GET/POST /api/v1/integrations/webhooks`, `PATCH/DELETE /api/v1/integrations/webhooks/{id}`, `POST .../{id}/rotate-secret`, `GET .../deliveries`.
- Import: `POST /api/v1/imports/{entity}`, `GET /api/v1/imports/{jobId}` (generalized).

## 11. Database changes
Tables: `reorder_rules`, `replenishment_suggestions`, `transfer_suggestions`, `report_definitions` (optional), `export_jobs`, `webhook_subscriptions`, `webhook_deliveries`, `outbox_messages` (if not already), `integration_endpoints`, `import_jobs` (shared). Reporting read-models/materialized views for heavy KPIs (e.g., movement aggregates), rebuildable from the ledger. Indexes for report filters (item, date ranges, warehouse, status). `numeric` precision preserved.

## 12. Security requirements
Permissions: `replenishment.rules.write`, `replenishment.suggestions.read`, `reporting.read`, `reporting.export`, `integrations.webhook.manage`, `integrations.import`. Exports and reports org-scoped and warehouse-scoped where applicable — no cross-tenant aggregation. Webhook secrets stored encrypted; outbound integration URLs allow-listed (SSRF protection). Export artifacts access-controlled and expiring. No sensitive data in webhook payloads beyond need.

## 13. Logging & observability
Audit rule changes, webhook subscription changes, export jobs. OTel spans for outbox dispatch, webhook delivery (with retry count), export runs. Metrics: suggestions generated, outbox lag, webhook success/failure/retry, export duration/size, report query latency. Dead-letter alerts.

## 14. Test cases
- Reorder suggestion generated exactly when stock at/below ROP (considering reserved + inbound); none above; suggestion never creates a PO.
- Transfer suggestion recommends moving surplus→deficit; recommendation only.
- Stock-card report reconstructs an item's ledger correctly; movement/receipts/issues reports match ledger totals.
- Near-expiry/slow-dead/below-min reports return correct sets; pick-accuracy/fill-rate/dock-to-stock computed from operational data.
- Export job runs in background, produces CSV/Excel, permissioned, org-scoped, injection-safe.
- Outbox: event written in same transaction as domain change; dispatcher delivers at-least-once; consumer idempotent; failed delivery retried then dead-lettered.
- Webhook signature valid and verifiable; tampered payload rejected by verifier; replay outside window rejected.
- Integration client resilient (timeout/retry) and SSRF-protected (disallowed URL rejected).
- Tenant isolation: reports/exports/webhooks never cross orgs.

## 15. Performance considerations
Heavy reports use read-models/materialized views (rebuildable from ledger), refreshed incrementally; never scan the full ledger per request. Exports and imports are background jobs. Dashboard KPIs cached with short TTL. Outbox dispatcher batched. Report endpoints paginated with max page size.

## 16. Migration considerations
Add read-models/materialized views (rebuildable, consistent with PHASE-04 rebuild). Outbox table if not present. Applies from empty DB. Webhook secrets column encrypted. Import framework generalizes PHASE-03 tables.

## 17. Documentation updates
OpenAPI for reports/replenishment/integrations. ADR: suggestions-not-auto-PO policy, outbox/webhook delivery + signing, reporting read-model strategy, SSRF/allow-list. `docs/GLOSSARY.md`. `CHANGELOG.md`, brain files. Document webhook payload schemas + signature verification for consumers.

## 18. Risks
- **Suggestions mistaken for auto-orders**. Mitigation: explicit recommendation-only, no PO creation, documented.
- **Report inconsistency vs ledger**. Mitigation: read-models rebuildable + reconciled against ledger totals in tests.
- **Webhook/outbox delivery loss or duplication**. Mitigation: outbox at-least-once + idempotent consumers + dead-letter + retries.
- **SSRF via integration URLs**. Mitigation: allow-list + validation.
- **Export data leakage**. Mitigation: org-scope + permission + expiring artifacts.

## 19. Step-by-step implementation plan
1. Reorder rules aggregate + endpoints.
2. Replenishment + transfer suggestion engine (read-only recommendations).
3. Reporting read-models/materialized views + report queries + dashboard KPIs.
4. Export job runner (background, CSV/Excel, permissioned, injection-safe).
5. Outbox dispatcher hosted service (at-least-once, retry, dead-letter).
6. Webhook subscriptions + HMAC signer + delivery worker + verification docs.
7. Integration HTTP clients (resilient, SSRF-protected) + generalized import framework.
8. Permissions/scoping/OpenAPI; tests; docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Suggestions generated correctly (never auto-PO).
- Reports/KPIs match ledger and operational data; dashboard endpoints live.
- Exports run in background, permissioned, injection-safe.
- Outbox + webhooks deliver reliably (at-least-once, signed, retried, dead-lettered).
- Integration clients resilient + SSRF-protected.

## 21. Quality Gate
- [ ] Suggestions are recommendations only; no auto-PO creation.
- [ ] Reports reconcile with ledger/operational totals.
- [ ] Exports background, permissioned, org-scoped, injection-safe.
- [ ] Outbox at-least-once + idempotent consumers + dead-letter; webhooks signed + verifiable.
- [ ] SSRF protection on integration/webhook URLs; tenant isolation on reports/exports/webhooks.
- [ ] Build clean; suite green; OpenAPI in sync.

## 22. Definition of Done
Reorder rules and suggestion engines produce correct recommendations; the full report/KPI/dashboard suite reconciles with the ledger; export jobs, the outbox dispatcher, signed webhooks, resilient integration clients, and the import framework are live, secure, and tested. Ready for PHASE-10.

## 23. Rollback/recovery considerations
Report read-models rebuildable from ledger. Outbox dead-letters replayable. Webhook secrets rotatable. Disable a webhook/integration without affecting core flows. Phase rollback pre-adoption = revert modules + migration.

## 24. Final checklist
- [ ] Reorder rules + replenishment/transfer suggestions (recommendation-only).
- [ ] Full report/KPI/dashboard suite reconciling with ledger.
- [ ] Background exports (CSV/Excel), permissioned, injection-safe.
- [ ] Outbox dispatcher + signed webhooks + resilient integration clients + import framework.
- [ ] SSRF/scoping/tests; docs/ADR/CHANGELOG/brain updated.
