# WarehousePlatform — DevOps & Deployment

Status: PHASE-00 baseline. Date: 2026-07-16. Owner: DevOps lead / Principal Architect.
Applies to: modular monolith deployed as a single API host process + PostgreSQL 18 (primary). SQL Server 2025 optional per ADR-0002.

Guiding principle (ponytail): the platform is **one deployable unit**. We do not build a fleet of microservice pipelines for a monolith. One image, one migration step, one health surface.

---

## 1. Environments

| Env | Purpose | DB | Auth (OIDC) | Data | Deploy trigger | Who approves |
|-----|---------|----|-----|------|----------------|--------------|
| **Development** | Local dev + Aspire dev-time orchestration (AppHost is NOT a runtime dep) | Postgres 18 via Testcontainers / local container | Keycloak 26 dev realm | synthetic seed | on save / `dotnet run` | developer |
| **Test** (CI) | Automated pipeline runs; ephemeral | Postgres 18 in Testcontainers, thrown away | test JWT signer / Keycloak test realm | seeded per test | every push / PR | automatic |
| **Staging** | Pre-prod mirror; load, E2E, migration rehearsal, smoke | dedicated Postgres 18 (prod-like) | Keycloak staging realm | anonymized/synthetic | on merge to `main` (auto) | automatic deploy, manual promote |
| **Production** | Pilot + live | Postgres 18 (or SQL Server 2025 per ADR) HA + backups | Keycloak prod realm / customer IdP | real | manual approval gate | release owner |

Config differs only by environment variables / secret store entries — **the same container image is promoted** Test→Staging→Prod. No per-env rebuild.

---

## 2. CI/CD pipeline — ordered stages

Stages run in order; a red stage stops the pipeline. Stages 1–12 run on every PR to `main`; 13+ run on merge / release.

| # | Stage | Command / tool | Fails build when | Notes |
|---|-------|----------------|------------------|-------|
| 1 | **Restore** | `dotnet restore` (Central Package Management via `Directory.Packages.props`) | version conflict, unpinned pkg | CPM: no floating versions. |
| 2 | **Format verify** | `dotnet format --verify-no-changes` | unformatted code | style is machine-enforced, not reviewed by humans. |
| 3 | **Build** | `dotnet build -c Release -warnaserror` | any compiler error; any **new undocumented** warning | warnings baseline tracked; new ones fail. |
| 4 | **Unit tests** | `dotnet test` (Domain + Application projects) | any failure | fast, no Docker. |
| 5 | **Integration tests** | `dotnet test` (Integration/DB/API projects) | any failure | needs Docker (Testcontainers, Postgres 18). |
| 6 | **Architecture tests** | `dotnet test` (ArchUnitNET project) | layering/boundary violation | Domain→no EF/ASP.NET; no cross-module internals. |
| 7 | **Security scanning (SAST)** | Roslyn security analyzers / CodeQL | high/critical finding | source-level. |
| 8 | **Dependency scanning** | `dotnet list package --vulnerable --include-transitive` + advisory DB | known high/critical CVE | see DEPENDENCIES.md. |
| 9 | **OpenAPI validation** | export `openapi.json`, diff vs committed contract | undocumented breaking change | contract test; breaking change needs version bump + note. |
| 10 | **Container build** | `docker build` (Linux, multi-stage, chiseled/distroless base) | build error | non-root, read-only rootfs where possible. |
| 11 | **Container scan** | Trivy/Grype on the built image | high/critical OS/lib CVE | scans final image, not builder. |
| 12 | **SBOM** | generate CycloneDX/SPDX SBOM, attach to artifact | generation error | supply-chain evidence. |
| 13 | **Publish artifacts** | push image to registry (immutable tag = git sha), store SBOM + openapi.json | push error | tag is the promotable unit. |
| 14 | **Deploy to Staging** | pull image, apply env/secrets, start | health check fail | same image that ships to prod. |
| 15 | **Run migrations (controlled)** | `dotnet ef database update` / bundled migrator **as a discrete job**, not app startup | migration error | see §4. Gated, logged, reversible-planned. |
| 16 | **Smoke tests (staging)** | health, auth handshake, one read, one guarded write | any failure | post-deploy smoke collection. |
| 17 | **Manual approval (prod)** | human gate | — | release owner reviews notes, scans, smoke. |
| 18 | **Production deploy** | promote same image; rolling/blue-green | health check fail → auto-halt | no rebuild between staging and prod. |
| 19 | **Run migrations (prod, controlled)** | migrator job before/with new app version | migration error → halt, rollback plan | never auto-run on every instance startup. |
| 20 | **Post-deploy smoke (prod)** | health + minimal guarded flow | failure → rollback | confirms live instance healthy. |
| 21 | **Rollback procedure** | redeploy previous image tag; migration compensation | invoked on smoke/health failure | see §6. |

---

## 3. Deployment targets

| Aspect | Choice | Note |
|--------|--------|------|
| Primary hosting | Linux containers (Docker/OCI) | smaller, cheaper, first-class .NET 10 support. |
| Windows hosting | Supported when a customer requires it (WPF back-office adjacency, on-prem Windows shop) | same image contract; .NET 10 cross-platform. |
| Orchestration (runtime) | Container runtime (Docker Compose for pilot; Kubernetes optional later) | **Aspire is dev-time only** — AppHost is not a production dependency. |
| Reverse proxy / TLS | Nginx (or equivalent: Caddy/Traefik/YARP) terminating TLS, forwarding to API | TLS mandatory in Staging/Prod. |
| Database | PostgreSQL 18 primary; SQL Server 2025 optional secondary (ADR-0002) | provider chosen per deployment, not per feature. |
| Object storage | S3-compatible / Azure Blob **only when attachments needed** (labels, docs, images) | not required from day one; abstract behind a port. |
| Cache | **Redis OPTIONAL, not required from start** | idempotency + outbox live in the DB first; Redis added only if measured need (ADR if adopted). |
| Cloud posture | On-prem / private cloud / public cloud — deployment-neutral | no hard cloud-vendor lock-in in code. |

---

## 4. Migrations — controlled, not automatic

Rules:
1. Migrations are **applied as a discrete, controlled deploy step** (a migrator job / one-shot container / `dotnet ef` bundle), **never auto-applied on every API instance at startup in Staging/Prod.** (Dev may auto-apply for convenience.)
2. Rationale: multiple API replicas starting simultaneously must not race to migrate; a bad migration must fail the *migration job*, not crash every replica; DBAs need a reviewable, reversible step.
3. Every migration **must apply cleanly from an empty database** (tested in CI, stage 5). This is a hard gate — see QUALITY_GATES.md.
4. Migration job runs **before** the new app version accepts traffic (expand/contract pattern for breaking schema changes: add nullable/new first, deploy code, backfill, then remove old in a later release).
5. Destructive migrations (drop column/table) require explicit sign-off in the release notes and a verified backup taken first.
6. The migrator uses a dedicated DB principal with DDL rights; the runtime app principal has DML-only rights (least privilege).

---

## 5. Secrets management

| Rule | Detail |
|------|--------|
| No secrets in repo | enforced by secret scanning (stage 7/8) and `.gitignore`; `appsettings.json` holds only non-secret defaults. |
| Source of secrets | environment variables injected from a secret store (Docker/K8s secrets, Vault, cloud KMS) — never committed. |
| Dev secrets | `dotnet user-secrets` locally; Keycloak dev client secret in user-secrets, not source. |
| Connection strings | from env/secret store; separate DDL (migrator) vs DML (runtime) credentials. |
| Rotation | OIDC client secrets, DB passwords, signing keys rotated on a schedule; app reads on restart/refresh; document rotation runbook per env. |
| Signing keys | if self-issuing (OpenIddict, ADR-0003) — keys in secret store, rotated, JWKS published. |

---

## 6. Backup / Restore / Rollback

**Backup**
- Postgres 18: nightly `pg_dump` (logical) + continuous WAL archiving / PITR for prod; retention per policy (e.g. 30d).
- Verify backups are readable — a backup never restored is a hope, not a backup.

**Restore**
- Documented, **rehearsed** procedure (`pg_restore` / PITR to a scratch instance). Restore drill is a release/nightly test, not first attempted during an incident.
- Post-restore: run **ledger↔balance reconciliation** (S19) to confirm data integrity.

**Rollback (app)**
- Redeploy the previous immutable image tag (kept in registry).
- Schema: forward-fix preferred. If a migration must be undone, use a **compensating migration** (expand/contract makes most rollbacks non-destructive because old columns still exist). Never `down`-migrate a prod DB that already took new writes without a data plan.

**Rollback decision:** post-deploy smoke or health failure → auto-halt rollout → redeploy previous tag → investigate. Documented in release notes per deploy.

---

## 7. Container image guidance

| Guideline | Detail |
|-----------|--------|
| Base | chiseled/distroless .NET 10 runtime; no shell/package manager in final image. |
| Multi-stage | build+test in SDK stage; ship only published output on runtime stage. |
| Non-root | run as non-root UID; read-only root filesystem; writable tmp only. |
| Tag | immutable = git commit sha; `latest` never deployed. |
| Health | container exposes `/health/live` + `/health/ready`; ready gates traffic (DB reachable, migrations at expected version). |
| Observability | OpenTelemetry .NET 1.16.x exports traces/metrics/logs (OTLP) to collector; correlation id on every request. |
| Size/secrets | no secrets baked in; no build args carrying secrets; SBOM attached (stage 12). |

---

## 8. Health, logs, metrics, traces (deploy gate inputs)

- Health: `/health/live` (process up), `/health/ready` (DB + migration version + OIDC discovery reachable).
- Logs: structured (JSON), correlation/trace id, no PII/secrets, tenant id where safe.
- Metrics: request rate/latency/error (RED), ledger post throughput, outbox lag, DB pool saturation.
- Traces: OTLP spans across API→Application→DB; sampled in prod.
These feed the DEPLOYMENT quality gate (QUALITY_GATES.md).
