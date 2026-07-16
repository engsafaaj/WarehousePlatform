# DEPLOYMENT.md — deploying WarehousePlatform (PHASE-12)

How to deploy the API to the pilot host and to a self-host/staging environment, run the controlled
migration step, and operate backup/restore/rollback. Decisions: [ADR-0015](decisions/ADR-0015-deployment-runtime-and-provider.md).
Target specifics (host, DB) live only in gitignored files — see [DEPLOYMENT_TARGET.md](DEPLOYMENT_TARGET.md).

> The API is the production runtime; **Aspire is dev-orchestration only**. Migrations are a **controlled,
> gated deploy step**, never auto-run in production (AGENTS.md §9).

## Current live deployment (pilot)

- **URL:** http://warehousepro.runasp.net — deployed via WebDeploy to MonsterASP.NET on **SQL Server**.
- **Auth:** self-issued pilot login (ADR-0016) — `POST /api/v1/auth/token` with `admin` / the pilot
  password in `deploy/pilot-secrets.env`. The symmetric `Jwt:SigningKey` mode is active (no external IdP).
- **Data:** seeded (DEMO org, MAIN/WEST warehouses, 10+ items, stock). The three clients point at this URL
  by default (see [CLIENTS.md](CLIENTS.md)).
- **Redeploy:** `bash deploy/webdeploy.sh` — publishes, injects `appsettings.Production.json` from the
  gitignored secrets (`deploy/make-appsettings.py`), runs the migrate step, and WebDeploy-syncs with
  `AppOffline`. Prereqs (all gitignored): `constring.txt`, `deploy/pilot-secrets.env`, `*.publishSettings`.
- **⚠ Pilot, not GA:** the shared credential + symmetric key are a pilot convenience; GA returns to external
  OIDC (ADR-0003) by dropping `Jwt:SigningKey` and setting `Jwt:Authority` (which removes `/auth/token`).
- **⚠ TLS:** the URL is `http://` today — put TLS at the edge before real use.

## Two deployment paths

| Path | Host | DB provider | Runtime | Use |
|------|------|-------------|---------|-----|
| **Pilot (primary)** | MonsterASP.NET | **SQL Server** | WebDeploy (MSDeploy) publish | The PHASE-12 pilot |
| **Self-host / staging** | any Docker host | PostgreSQL 18 | container + reverse proxy | Rehearsal, drills, self-host |

Provider is chosen by config `Database:Provider` (`Postgres` | `SqlServer`). One build serves both.

## Secrets (never in the repo — AGENTS.md §8)
- Connection string, WebDeploy password, OIDC authority come from the **host environment / CI secrets**.
- `constring.txt` and `*-WebDeploy.publishSettings` are **gitignored**; TLS certs are mounted, not committed.
- Least-privilege DB role: the app role must not be able to UPDATE/DELETE the ledger (the trigger enforces it too).

## The controlled migration step
The API applies migrations only via the explicit command (exit 0 success / 1 failure):
```bash
# provider + connection come from config/env; run BEFORE the app rolls out, after a backup
Database__Provider=SqlServer ConnectionStrings__warehouse="<from secret>" \
  dotnet run --project src/Bootstrap/WarehousePlatform.Api -- migrate
```
CI/CD and compose gate the app rollout on this step's exit code. Production startup never auto-migrates.

### Regenerating the SQL Server migration set (when the model changes)
There are two migration sets (one per provider); keep them in lockstep with the model.
```bash
# PostgreSQL (primary) — unchanged workflow
dotnet ef migrations add <Name> \
  --project src/Persistence/WarehousePlatform.Persistence \
  --startup-project src/Bootstrap/WarehousePlatform.Api

# SQL Server — env selects the provider; migrations land in the SqlServer assembly
Database__Provider=SqlServer dotnet ef migrations add <Name> \
  --project src/Persistence/WarehousePlatform.Persistence.SqlServer \
  --startup-project src/Bootstrap/WarehousePlatform.Api
```
The append-only ledger trigger is a hand-written migration (`SqlServerLedgerTrigger`) — an architecture
test asserts it stays present.

## Pilot deploy (WebDeploy + SQL Server)
1. **Backup** the SQL Server DB (`scripts/backup.sh`, `DB_PROVIDER=SqlServer`) — the rollback anchor.
2. **Migrate**: run the `migrate` command against SQL Server (above). Gate on exit 0.
3. **Publish & WebDeploy**: `dotnet publish -c Release /p:DeployOnBuild=true /p:PublishProfile=<profile> /p:Password=<secret>`.
4. **Seed** is part of `migrate` (idempotent permission catalog).
5. **Smoke**: `BASE_URL=<public-url> scripts/smoke.sh` (health, ping, 401-on-anonymous; add `BEARER` for an authed read).
6. **TLS**: the pilot URL is `http://` today — put TLS at the edge before real use (ADR-0015).

## Self-host / staging deploy (containers + PostgreSQL)
```bash
cd deploy
cp .env.example .env   # fill POSTGRES_PASSWORD, WAREHOUSE_DB_CONNECTION, OIDC_AUTHORITY (never commit .env)
# staging (build from source)
docker compose -f docker-compose.yml -f docker-compose.staging.yml up -d --build
# production-style (pushed image + limits); requires IMAGE_TAG
IMAGE_TAG=ghcr.io/<org>/warehouseplatform-api:<ver> \
  docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d
```
The `migrate` service runs to completion first; `api` starts only if it exited 0. The `proxy` terminates
TLS (mount certs at `deploy/reverse-proxy/certs`) and sets HSTS/security headers.

## CI/CD
`.github/workflows/release.yml` (on a `v*` tag): build → test → **container** (Trivy scan fail-on-CRITICAL/HIGH
+ CycloneDX SBOM + push) → **deploy** (migrate SQL Server → WebDeploy → smoke), gated by a protected
`production` environment (manual approval). `.github/workflows/ci.yml` runs build+tests on every push/PR.

## Backup / restore / rollback (drill in staging)
- **Backup**: `scripts/backup.sh` (Postgres `pg_dump` custom / SQL Server `BACKUP DATABASE`).
- **Restore**: `scripts/restore.sh <file>` → then reconcile→rebuild and assert **drift = 0** (RUNBOOK).
- **Rollback**: `PREVIOUS_TAG=<image> scripts/rollback.sh` (app), pre-migration backup (data).

## What is runtime/device-gated (not runnable headless; do on real infra)
Building/pushing the image, container scan + SBOM, applying the SQL Server migration to an empty DB +
validating the trigger, WebDeploy to the host, TLS at the edge, backup/restore/rollback drills, and the
pilot itself. Everything code-level (provider switch, SQL Server migration generation, the `migrate`
command's exit codes, compose/CI YAML validity, script syntax) is verified — see ADR-0015 and the SESSION_LOG.
