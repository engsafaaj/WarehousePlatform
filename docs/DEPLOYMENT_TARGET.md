# Deployment Target (for PHASE-12)

Status: recorded 2026-07-16 for the upcoming deployment phase. **Contains no secrets** — see the security note.

## Security note (read first)
All target-specific values — the site id, DB host/name/user, and both passwords — live **only** in two local
files that are **gitignored and must never be committed** (AGENTS.md §8):
- `*-WebDeploy.publishSettings` — WebDeploy publish profile (publish URL, site id, user, password).
- `constring.txt` — the database connection string (server, database, user, password).

Both are ignored via `.gitignore` ("Deployment secrets" section). This doc keeps **no** account identifiers;
read them from those files. In production these values must come from the host's environment / secret store,
**not** from files in the repo.

## Target (abstract — specifics are in the gitignored files)
- **App host**: MonsterASP.NET free hosting — public app URL **http://warehousepro.runasp.net/**.
- **Publish method**: **WebDeploy (MSDeploy)** — endpoint, site id, user and password from the publish profile.
- **Database**: **Microsoft SQL Server** (server/database/user/password from `constring.txt`;
  `Encrypt=True; TrustServerCertificate=True; MultipleActiveResultSets=True`).

## ⚠️ Important: the deployment DB is SQL Server, not PostgreSQL
The project's **primary** database is PostgreSQL 18 (ADR-0002), but this hosting only offers **SQL Server**.
ADR-0002 deliberately kept EF Core usage **provider-neutral so SQL Server stays a viable option** — this is
where that pays off. For PHASE-12 deployment to this target:
- Run the API against the **SQL Server** provider (`Microsoft.EntityFrameworkCore.SqlServer`) using the
  connection string from `constring.txt` (supplied via configuration/secret store at deploy time, not the repo).
- The migrations are generated against Npgsql (PostgreSQL). **SQL Server needs its own migration set** (or a
  provider-switch at the `AddDbContext` level with SQL-Server-generated migrations). Rehearse migration from an
  empty SQL Server DB (PHASE-10 migration-rehearsal item, now targeting SQL Server).
- Verify provider-specific concerns: the ledger append-only **trigger** (PHASE-04) is written for PostgreSQL —
  the SQL Server deployment needs an equivalent trigger or relies on the code-level `SaveChanges` guard; the
  `ck_stock_balances_non_negative` CHECK is standard SQL and portable.
- HTTPS: the destination app URL is currently `http://` — ensure TLS at the edge before production use.

## Deploy checklist (PHASE-12, expanded from RUNBOOK.md)
1. Provision config/secrets from the host (connection string, OIDC authority) — never from the repo.
2. Choose the SQL Server provider + generate/apply the SQL Server migration set from an empty DB (controlled step).
3. Seed the permission catalog (`DatabaseSeeder`), idempotent.
4. Smoke test `/health/ready`, auth, a movement post, reconcile → drift 0.
5. Confirm the append-only ledger guarantee holds on SQL Server (trigger or code guard).
