# Handoff

**From:** Session 010 (PHASE-09 + PHASE-10, 2026-07-16) → **To:** next agent/developer

## State in one line
PHASES 01–10 are complete: the API is a hardened **release candidate** covering the full inventory loop, with replenishment/reporting/integrations added and an OWASP/hardening pass done. Next is **PHASE-11 (thin client prototypes)**.

## What you are inheriting (PHASE-09 + PHASE-10)
- `Replenishment.Domain`: `ReorderRule`. `Integrations.Domain`: `OutboxMessage`, `WebhookSubscription`, `WebhookDelivery`.
- `Persistence.Replenishment.ReplenishmentService`: `UpsertRuleAsync`, `ReplenishmentSuggestionsAsync`, `TransferSuggestionsAsync` (recommendation-only).
- `Persistence.Reporting.ReportingService`: `StockCardAsync`, `MovementsAsync`, `ByMovementTypeAsync`, `BelowMinAsync`, `DashboardSummaryAsync` (read-only, reconcile with the ledger).
- `Persistence.Integrations.IntegrationsService`: `CreateWebhookAsync` (SSRF-guarded), `EnqueueEventAsync`, `DispatchPendingAsync` (at-least-once, HMAC-signed deliveries).
- BuildingBlocks: `WebhookSigner` (HMAC-SHA256 + replay window, constant-time verify) and `OutboundUrlGuard` (SSRF).
- Endpoints `/api/v1/replenishment/*`, `/api/v1/reports/*`, `/api/v1/dashboard/summary`, `/api/v1/exports`, `/api/v1/integrations/*`. 6 permissions. EF migration `ReplenishmentIntegrations` (4 tables). ADR-0013.
- RC docs: `SECURITY_REVIEW_RESULTS.md`, `PERF_BASELINE.md`, `RUNBOOK.md`, `RELEASE_NOTES_RC.md`, `API_REFERENCE.md`.

## The patterns that matter for PHASE-11
- **The API is the single source of truth**; clients are thin OpenAPI consumers with **no business logic**. OpenAPI 3.1 is at `/openapi/v1.json` — generate the SDK from it. Pick Kiota or NSwag (write the ADR).
- **Auth**: external OIDC, Authorization Code + PKCE for user apps; the API is a JWT resource server. Token storage per platform (Blazor BFF/cookie, WPF secure storage, MAUI SecureStorage) — never browser local storage.
- Prove auth + SDK + a couple of round-trips (list items, post a movement, read balances). Keep it a prototype.

## Watch-outs
- **KI-005**: negative-stock override persistence deferred (DB floor stands).
- **Runtime-gated** (Docker/staging, CI): load/failure tests, backup/restore drill, live migration timing, the 3 Docker-gated tests, and hosted workers (outbox dispatch loop, webhook HTTP delivery, export/import runners). The dispatch/sign *logic* ships and is tested; the HTTP send loop is a deployment concern (ADR-0013).
- Don't regress the RC: keep `-warnaserror` clean and the 147-test suite green.

## How to build & test
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```
Solution-level `dotnet test` mis-discovers under MTP — run projects individually (KI-002). The `InventoryEngineHarness` now has `Replenishment(...)`, `Reporting(...)`, `Integrations(...)`, `IssueAsync(...)` helpers plus the RC reconcile-invariant tests.

## Your first move
1. Run the session-start sequence in [AGENTS.md](../AGENTS.md) §2; confirm build + tests green (147 pass / 3 skip).
2. If instructed, execute **PHASE-11** only (thin client prototypes). Plan: [docs/phases/PHASE-11.md](../docs/phases/PHASE-11.md). Consider tagging the RC first (maintainer action; see RELEASE_NOTES_RC.md).
