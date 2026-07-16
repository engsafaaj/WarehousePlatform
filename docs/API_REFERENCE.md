# API Reference

The **single source of truth** is the generated OpenAPI 3.1 document at **`/openapi/v1.json`** (served by the
API; `WithOpenApi()` is not used — ASPDEPR002). This file is a human index of the surface; regenerate/curate
the full reference from the OpenAPI document at release time.

Conventions (verified in the PHASE-10 API-consistency review):
- **Versioning**: all endpoints under `/api/v1`.
- **Errors**: Problem Details (RFC 9457) with a stable `code`, `correlationId`, `traceId`; never a stack trace.
- **Pagination**: list/report endpoints are capped (max 500 rows); no open queries.
- **Idempotency**: `Idempotency-Key` header on posting/sensitive ops (movements, receipts, dispatch,
  disposition, relocation, scrap, quarantine release, outbox-driven flows).
- **Authorization**: every business endpoint requires an explicit permission; org + warehouse scoped.

## Endpoint index by module
- **Identity / Me / Organizations**: `/api/v1/me`, `/api/v1/organizations/*`, `/api/v1/identity/*` (02)
- **Catalog & topology**: `/api/v1/items`, `/api/v1/uoms`, `/api/v1/reason-codes`, `/api/v1/warehouses/*`, import/export (03)
- **Inventory**: `/api/v1/inventory/*` — movements, reservations, reverse, balances, ledger, lots, serials, reconcile, rebuild (04)
- **Inbound**: `/api/v1/inbound/*` — expected-receipts, receipts, putaway-tasks (05)
- **Internal ops**: `/api/v1/internal/*` — relocations, transfers, reservations, stock status, scrap, adjustments, cycle-counts, physical-inventories, replenishment-tasks, warehouse policies (06)
- **Outbound**: `/api/v1/outbound/*` — issue-orders, pick-tasks, backorders, packages, dispatches (07)
- **Returns**: `/api/v1/returns/*` — returns, dispositions, RMAs (08)
- **Quality**: `/api/v1/quality/*` — orders, sampling-plans, quarantine release, rework, trace (backward/forward), recall-simulations, expiry (08)
- **Replenishment**: `/api/v1/replenishment/*` — rules, suggestions (09)
- **Reports & dashboard**: `/api/v1/reports/*`, `/api/v1/dashboard/summary`, `/api/v1/exports` (09)
- **Integrations**: `/api/v1/integrations/webhooks/*`, `/api/v1/integrations/outbox/dispatch` (09)
- **Health**: `/health/live`, `/health/ready`, `/api/v1/ping` (anonymous)

For request/response schemas, error codes, and examples, consult `/openapi/v1.json`.
