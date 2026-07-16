# Release Notes — Release Candidate (RC)

Date: 2026-07-16. Build: `dotnet build -warnaserror` clean (0 warnings). Tests: 147 passed, 3 Docker-gated skips, 0 failed.

The WarehousePlatform API is a hardened release candidate covering the full inventory operational loop. The
ASP.NET Core Web API is the single source of truth for all business rules; WPF/MAUI/Blazor clients (PHASE-11)
consume the OpenAPI contract.

## What's in the RC (PHASES 01–10)
- **Foundation**: modular monolith, Clean/Hexagonal per module; identity/OIDC JWT resource server; central
  tenant isolation; immutable audit; security headers; rate limiting. (01–02)
- **Master data**: catalog (items, UOM star model, reason codes) + warehouse topology. (03)
- **Inventory ledger** (the core): immutable append-only `InventoryTransaction` + rebuildable `StockBalance`
  projection; `MovementEngine` as the single posting path — idempotency, optimistic concurrency (409),
  non-negative stock, lots/serials/FEFO, reversal. (04)
- **Operations**: inbound & putaway (05); internal ops — relocation, transfers, adjustments+SoD, scrap,
  cycle/physical counts, replenishment (06); outbound — issue orders, FIFO/FEFO allocation, pick/short/
  backorder, pack, dispatch, reversal (07); returns, quality (sampling/acceptance), and ledger-derived
  traceability + recall + expiry (08).
- **Intelligence & connectivity**: reorder rules + recommendation-only suggestions; reporting/KPIs reconciling
  with the ledger; CSV-injection-safe exports; the transactional Outbox + HMAC-signed webhooks + SSRF guard. (09)
- **Hardening**: OWASP API Top 10 review, index/API-consistency review, RC docs, cross-phase reconciliation
  invariant tests. (10)

Architecture decisions: ADR-0001 … ADR-0013 (all Accepted). Contract: OpenAPI 3.1 at `/openapi/v1.json`.

## Known limitations / deferred (see KNOWN_ISSUES.md, STATE.yaml)
- **KI-005**: the per-warehouse negative-stock override is wired but the PHASE-04 DB non-negative floor blocks
  persistence (`inventory.negative_stock_forbidden`). Relaxing it is a deferred, ADR-gated decision.
- **Runtime-gated** (Docker/staging, run in CI): live migration-apply timing, real-parallel reservation race,
  DB-trigger immutability, load & failure tests, backup/restore drill.
- **Deferred hosted workers**: the outbox dispatch loop, webhook HTTP delivery/retry, and background export/
  import job runners ship as domain+dispatch logic; the hosted `BackgroundService` HTTP send is a deployment
  concern (ADR-0013). Materialized report read-models deferred until scale demands them.
- Wave/cluster/zone picking (PHASE-13); auto-PO generation (out of scope by design).

## Verify locally
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```

## Tag the RC
Once the CI (Docker) suite is green, tag from the release commit:
`git tag -a v1.0.0-rc.1 -m "WarehousePlatform RC1 (PHASES 01–10)"` — tagging is a release action, performed by
the maintainer (not automated here). Next: PHASE-11 (clients), PHASE-12 (deployment).
