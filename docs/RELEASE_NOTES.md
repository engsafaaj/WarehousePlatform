# Release Notes — WarehousePlatform

RC-tag and GA-track release notes. For the RC scope summary (PHASES 01–10) see
[RELEASE_NOTES_RC.md](RELEASE_NOTES_RC.md).

## PHASE-12 — Deployment & Pilot (deployment-ready) — 2026-07-16

The platform is now **deployable to its pilot target**. This release adds the deployment machinery and
the second database provider needed by the pilot host, without changing any business logic.

### Highlights
- **SQL Server support** alongside PostgreSQL, selected by config (`Database:Provider`). ADR-0002's
  provider-neutral EF pays off: one model, two migration sets. The pilot host (MonsterASP.NET, WebDeploy)
  runs on SQL Server; self-host/staging runs on PostgreSQL. ([ADR-0015](decisions/ADR-0015-deployment-runtime-and-provider.md))
- **Ledger immutability on every provider** — the append-only guarantee is enforced on SQL Server by a
  T-SQL trigger equivalent to the PostgreSQL one, guarded by an architecture test.
- **Controlled migration deploy step** — `WarehousePlatform.Api migrate` applies the configured provider's
  migrations + seeds, exits 0/1; production never auto-migrates.
- **Containerized self-host stack** — non-root `Dockerfile.api` + `docker-compose` (base/staging/prod) with
  a migrate-then-app ordering, an nginx reverse proxy (TLS/HSTS/security headers), and an OTel collector.
- **CI/CD** — `release.yml`: build → test → container scan (Trivy) + SBOM (CycloneDX) + push → gated deploy
  (migrate → WebDeploy → smoke).
- **Ops scripts** — `backup.sh` / `restore.sh` / `rollback.sh` / `smoke.sh` (both providers).
- Docs: [DEPLOYMENT.md](DEPLOYMENT.md), updated [RUNBOOK.md](RUNBOOK.md), ADR-0015.

### Quality
- Root `dotnet build -warnaserror`: 0 warnings, 0 errors. Server suite green (arch tests +2 for PHASE-12).
- SQL Server migration set generates and compiles; `migrate` returns exit 1 on an unreachable DB (fail-closed).

### Runtime/infra-gated (do on the real host — see DEPLOYMENT.md)
Building/pushing the image, container scan + SBOM, applying the SQL Server migration to an empty DB +
validating the trigger, WebDeploy to the pilot, TLS at the edge, backup/restore/rollback drills, and the
pilot deployment with real users.

### Upgrade / deploy notes
- Provide secrets from the host/CI (connection string, WebDeploy password, OIDC authority) — never the repo.
- Keep the two migration sets in lockstep with the model (regeneration commands in DEPLOYMENT.md).
- Add TLS at the edge before production use (the pilot URL is currently `http://`).
