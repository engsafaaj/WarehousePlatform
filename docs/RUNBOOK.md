# Operational Runbook (Draft) — Release Candidate

Status: PHASE-10 (RC). Date: 2026-07-16. Audience: operators/DevOps. Full production runbook lands in PHASE-12.

## Deploy
1. **Migrations are a controlled deploy step** — never auto-applied on prod startup (AGENTS.md §9). Apply with:
   `dotnet ef database update --startup-project src/Bootstrap/WarehousePlatform.Api` (or a bundled migrations script).
   Migrations must run from an **empty DB** (verified) and are forward-only.
2. **Seed the permission catalog**: `DatabaseSeeder.SeedPermissionCatalogAsync` (idempotent; safe every start).
3. Configure the `warehouse` connection string and the external OIDC authority; provide secrets via the
   platform secret store (never the repo).
4. Health checks: `/health/live` (liveness) and `/health/ready` (readiness — DB reachable).

## Inventory recovery (drift or projection corruption)
The ledger (`inventory_transactions`) is the source of truth; `stock_balances` is a rebuildable projection.
1. **Reconcile**: `POST /api/v1/inventory/reconcile` → drift report (`reporting`/admin permission).
2. If drift is non-zero, **rebuild**: `POST /api/v1/inventory/rebuild` → overwrites the projection from the ledger.
3. Confirm reconcile is clean afterward. (The ledger itself is immutable — never edited.)

## Outbox / webhooks
- **Dispatch pending events**: `POST /api/v1/integrations/outbox/dispatch` (the hosted dispatcher loop does this on a schedule in production).
- **Dead-letters**: messages/deliveries dead-letter after `OutboxMessage.MaxAttempts` (5). Inspect `webhook_deliveries`; replay by re-enqueuing or resetting once the receiver is healthy.
- **Rotate a webhook secret**: `POST /api/v1/integrations/webhooks/{id}/rotate-secret`. Disable without deleting: `DELETE /api/v1/integrations/webhooks/{id}` (sets inactive).
- **Signature verification for consumers**: HMAC-SHA256 over `"{unixTimestamp}.{body}"` with the subscription secret; reject if outside the 300 s replay window. See `WebhookSigner`.

## Backup / restore (Postgres) — runtime-gated drill
1. Backup: `pg_dump` (custom format) on a schedule; store off-host with retention.
2. Restore drill: `pg_restore` into a scratch DB, then **reconcile** and confirm drift = 0 and a smoke test passes.
3. Document RPO/RTO in PHASE-12. (The drill itself needs a Postgres/staging environment — Docker-gated.)

## Rate limiting & scaling
Single-instance rate limiting is active. Moving beyond one instance requires a **distributed** limiter
(PHASE-12). Migrations, backups, and the outbox dispatcher must be singletons or leader-elected.

## Incident quick reference
- Stock looks wrong → reconcile → rebuild (above); never edit the ledger.
- Webhooks not delivering → check dead-letters + receiver health → replay.
- DB unavailable → API returns 503 + Problem Details; no data corruption (ledger is transactional).

## PHASE-12 deployment (see docs/DEPLOYMENT.md, ADR-0015)
- **Provider**: `Database:Provider` = `Postgres` (primary/self-host) or `SqlServer` (pilot host). One build, two migration sets.
- **Controlled migration step** (never auto-run in prod): backup first, then
  `Database__Provider=<p> ConnectionStrings__warehouse=<secret> dotnet run --project src/Bootstrap/WarehousePlatform.Api -- migrate`
  (exit 0 = ok, 1 = fail → do not roll out). Then smoke: `BASE_URL=<url> scripts/smoke.sh`.
- **Ledger immutability on SQL Server**: enforced by `trg_inventory_transactions_immutable` (T-SQL) in the SqlServer migration set + the code guard (arch test asserts it).
- **Backup / restore / rollback**: `scripts/backup.sh`, `scripts/restore.sh <file>` (then reconcile→rebuild, drift = 0), `PREVIOUS_TAG=<image> scripts/rollback.sh`.
- **Self-host/staging**: `deploy/docker-compose*.yml` (migrate service gates the app; nginx does TLS/HSTS). Pilot: WebDeploy to MonsterASP.NET (`.github/workflows/release.yml`).
- **TLS**: pilot URL is `http://` today — terminate TLS at the edge before production use.
