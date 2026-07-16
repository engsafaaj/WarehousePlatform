# ADR-0015 — Production runtime, database provider, and the migration deploy step

- Status: Accepted
- Date: 2026-07-16
- Relates: ADR-0002 (database / provider-neutral EF), ADR-0008 (ledger immutability), AGENTS.md §9 (DB/migrations), docs/DEPLOYMENT_TARGET.md

## Context
PHASE-12 takes the RC to a real, recoverable deployment and a pilot. The recorded pilot target
(docs/DEPLOYMENT_TARGET.md) is **MonsterASP.NET** free hosting via **WebDeploy (MSDeploy)**, whose only
database option is **SQL Server** — not the project's primary PostgreSQL 18 (ADR-0002). ADR-0002
deliberately kept EF usage provider-neutral precisely so SQL Server stays viable; this ADR records how
that is realised, plus the production runtime and the migration discipline.

## Decisions

1. **Two supported database providers, one model; provider chosen by config.** `Database:Provider`
   (`Postgres` default, `SqlServer`) selects the provider in `AddWarehouseDatabase` (API composition).
   The EF model/configurations are provider-neutral (verified: no PostgreSQL-specific column types), so
   there is **one model** and **two migration sets**, not two schemas.

2. **Separate migration assemblies (EF multi-provider pattern).** PostgreSQL migrations stay in
   `WarehousePlatform.Persistence`; SQL Server migrations live in a dedicated assembly
   `WarehousePlatform.Persistence.SqlServer`. A **single** design-time factory (`WarehouseDbContextFactory`)
   picks the provider from `Database__Provider` and routes SQL Server migrations to that assembly via
   `MigrationsAssembly`. One factory avoids the EF "multiple design-time factories" ambiguity.

3. **Ledger immutability holds on every provider.** The append-only guarantee (ADR-0008) is enforced by
   the `MovementEngine` in code AND a database trigger as last-line defence. The PostgreSQL trigger is
   provider-specific, so the SQL Server migration set adds the **T-SQL equivalent**
   (`trg_inventory_transactions_immutable`, `AFTER UPDATE, DELETE … THROW`). An architecture test asserts
   the SQL Server set carries it — a missing trigger would silently weaken the core invariant.

4. **Migrations are a controlled, gated deploy step — never auto-run in production.** The API exposes a
   `migrate` command (`WarehousePlatform.Api migrate`) that applies the configured provider's migration
   set + seeds the permission catalog, then exits **0 on success / 1 on failure**. Production **never**
   auto-migrates on a normal startup (AGENTS.md §9); the dev-only best-effort migrate is gated to
   `IsDevelopment()`. CI/CD and compose run `migrate` first and gate the app rollout on its exit code,
   after taking a pre-migration backup (the rollback anchor).

5. **Production runtime = the app itself, not Aspire.** Aspire is dev-orchestration only. Production runs
   the published API (a) via **WebDeploy** to the MonsterASP.NET pilot host on SQL Server (primary target),
   or (b) as a **container** (`deploy/Dockerfile.api`, non-root) behind a reverse proxy on PostgreSQL for
   self-host/staging (`deploy/docker-compose*.yml`). Both are provided; the pilot uses (a).

6. **TLS, secrets, and admin-endpoint isolation at the edge.** TLS terminates at the reverse proxy
   (HSTS + security headers); the pilot URL is `http://` today so **TLS must be added at the edge before
   production use**. All secrets (connection string, WebDeploy password, OIDC authority) come from the
   host environment / CI secrets — never the repo (`constring.txt` and `*.publishSettings` are gitignored).
   Admin/ops endpoints (reconcile/rebuild) are network-restricted at the proxy.

## Consequences
- The same build deploys to SQL Server (pilot) or PostgreSQL (self-host/staging) by config alone.
- A second migration set must be kept in lockstep with the model (regenerate both when the model changes —
  see docs/DEPLOYMENT.md); the model-neutrality check and the trigger test guard against drift.
- The migration deploy step is scriptable and CI-gateable; a failed migration blocks rollout by exit code.

## What is verified vs runtime-gated
- **Verified headless:** provider switch builds; SQL Server migration set generates and compiles; the
  T-SQL trigger is present (arch test); the `migrate` command runs and returns exit 1 on an unreachable DB;
  compose files and CI/CD YAML validate; ops scripts pass `bash -n`.
- **Runtime-gated (needs the real host/DB/daemon, documented in DEPLOYMENT.md/RUNBOOK.md):** building/pushing
  the container image, container scan + SBOM, applying the SQL Server migration to an empty DB + trigger
  validation, WebDeploy to the pilot, TLS at the edge, backup/restore/rollback drills, and the pilot itself.

## Alternatives considered
- **Docker/Kubernetes as the pilot runtime** (PHASE-12.md's generic vision): rejected for the pilot because
  the chosen free host offers WebDeploy + SQL Server, not containers; kept as the self-host/staging path.
- **A second DbContext or a second model for SQL Server**: rejected — the model is provider-neutral, so one
  model + two migration sets is simpler and keeps a single source of truth.
- **Auto-migrate on production startup**: rejected (AGENTS.md §9) — unsafe; migration is a gated step.
