# PHASE-12 — Deployment & Pilot

## 1. Phase name
Deployment & Pilot.

## 2. Goal
Take the release candidate to a running, observable, recoverable deployment and a real pilot: Docker images, Docker Compose (or suitable environment), reverse proxy with TLS, secrets management, database migrations as a controlled deploy step, staging and production profiles, CI/CD, container scanning and SBOM, health checks, logs/metrics/traces, backup/restore/rollback, smoke tests, a pilot deployment, a runbook, and release notes.

## 3. Why it comes in this order
Deployment requires a hardened RC (PHASE-10) and validated clients (PHASE-11). The pilot is the final validation before general availability and depends on everything before it being stable and recoverable.

## 4. Prerequisites
PHASE-10 RC tagged; PHASE-11 client prototypes available for pilot users. Target infra (VM/Kubernetes/Compose host), domain/TLS certs, OIDC provider reachable from the environment.

## 5. In-scope
- **Docker images** for the API host (and AppHost-independent runtime; Aspire is dev-orchestration only, not the production runtime).
- **Docker Compose** (or Kubernetes manifests if chosen) for API + Postgres + reverse proxy + OIDC (external) + observability collector.
- **Reverse proxy** (e.g., nginx/Traefik/YARP) with **TLS** termination, HSTS, security headers.
- **Secrets** management (env/secret store; no secrets in images or repo).
- **DB migrations as a controlled deploy step** (run once, gated, idempotent; not on every app start in production).
- **Staging** and **production** profiles/config.
- **CI/CD** pipeline: build → test → scan → SBOM → image push → deploy (staging → prod with approval).
- **Container scanning** (Trivy/Grype) and **SBOM** (CycloneDX/SPDX).
- **Health checks** wired to orchestrator/proxy; **logs/metrics/traces** exported (OTel collector → backend).
- **Backup / restore / rollback** procedures (automated + documented).
- **Smoke tests** post-deploy.
- **Pilot deployment** to a limited real user group.
- **Runbook** and **release notes**.

## 6. Out-of-scope
- Full multi-region/HA scaling, autoscaling policies (backlog).
- Commercial SaaS multi-company packaging (PHASE-13 backlog).
- Full client platform rollout (PHASE-13).

## 7. Affected modules
No business logic changes; packaging, configuration, and operational concerns across the whole platform. Migration runner may be a small dedicated entrypoint.

## 8. Expected files/projects
```
deploy/
  Dockerfile.api
  docker-compose.yml          (base)
  docker-compose.staging.yml  docker-compose.prod.yml   (overrides)
  reverse-proxy/              (nginx/Traefik config, TLS)
  otel-collector/             (config)
  migrations/                 (migration-runner entrypoint or job)
.github/workflows/            (or equivalent) build-test-scan-sbom-deploy pipelines
scripts/                      (backup.sh, restore.sh, rollback.sh, smoke.sh)
docs/RUNBOOK.md               (operational runbook)
docs/RELEASE_NOTES.md
docs/DEPLOYMENT.md
```

## 9. Domain rules
No new domain rules. Operational invariants to preserve in production: ledger immutability, tenant isolation, idempotency, backup consistency; the inventory reconcile→rebuild recovery procedure must be runnable in the deployed environment.

## 10. Expected API endpoints
No new endpoints. Ensure `/health/live` and `/health/ready` are wired to the orchestrator/proxy; `/openapi/v1.json` served (optionally restricted in prod); admin endpoints (reconcile/rebuild/export) reachable but permission-guarded and network-restricted.

## 11. Database changes
No schema changes. Migrations are applied as a **controlled deploy step** (a gated job/entrypoint), rehearsed in PHASE-10, run against staging then production. Backups scheduled; PITR configured if available. Verify migration idempotency and ordering in the pipeline.

## 12. Security requirements
TLS enforced end to end; HSTS + security headers at the proxy; secrets from a secret store (never in images/compose committed values); least-privilege DB credentials (app role cannot UPDATE/DELETE the ledger); container images scanned (no unresolved critical/high CVEs) and SBOM produced; network policy restricts admin endpoints; OIDC production realm configured; rate limiting active (distributed store in prod); audit log persisted and backed up; no sensitive data in logs.

## 13. Logging & observability
OTel collector exports traces/metrics/logs to the chosen backend; dashboards for latency/error/saturation and inventory-specific metrics (postings, reconcile drift, outbox lag). Alerts on health-check failures, error-rate spikes, outbox dead-letters, backup failures, and reconciliation drift > 0. Log retention and PII policy enforced.

## 14. Test cases
- Image builds reproducibly; container starts and passes health checks behind the proxy over TLS.
- Migration deploy step applies cleanly to staging (from a copy of prod-like data) and is idempotent on re-run.
- Smoke tests post-deploy: login, item search, stock inquiry, one write op succeed against the deployed API.
- Backup → restore drill in staging reproduces data; post-restore reconciliation drift = 0.
- Rollback: deploy N, then roll back to N-1 image; system healthy; data intact.
- Container scan reports no unresolved critical/high; SBOM generated and attached.
- Failure: kill the DB container ⇒ readiness fails, proxy stops routing, no data corruption; recovery on restart.
- Security: TLS/HSTS/headers present; admin endpoints not publicly reachable; secrets not in image layers.
- Pilot acceptance: pilot users complete core flows; feedback captured.

## 15. Performance considerations
Right-size container resources (CPU/memory) from PHASE-10 baselines. Connection pooling to Postgres tuned. Reverse proxy timeouts/limits set. Verify observability overhead acceptable in prod profile. Confirm SLOs still met in the deployed environment.

## 16. Migration considerations
Migrations run as a discrete, gated step (job) before app rollout — never automatically on every prod app start. Maintain forward-only discipline; document any irreversible migration and its backup checkpoint. Keep a pre-migration backup as the rollback anchor. Rehearsed procedure from PHASE-10 is the source of truth.

## 17. Documentation updates
`docs/DEPLOYMENT.md` (environments, images, compose/k8s, TLS, secrets, migration step, CI/CD). `docs/RUNBOOK.md` (deploy, rollback, backup/restore, incident response incl. inventory reconcile→rebuild, on-call). `docs/RELEASE_NOTES.md`. ADR: production runtime (not Aspire), reverse proxy, secrets, migration-as-deploy-step, backup/restore strategy. `CHANGELOG.md`, brain files.

## 18. Risks
- **Migration failure in prod**. Mitigation: gated step + pre-migration backup + staging rehearsal + rollback plan.
- **Secret leakage in images**. Mitigation: secret store + image scan + no committed secrets.
- **Aspire mistaken for prod runtime**. Mitigation: explicit prod runtime image; Aspire dev-only (documented).
- **Unrecoverable data loss**. Mitigation: tested backup/restore + PITR + ledger reconcile/rebuild.
- **Pilot instability**. Mitigation: smoke tests + monitoring + fast rollback.

## 19. Step-by-step implementation plan
1. Author `Dockerfile.api` (runtime image, non-root, minimal); build reproducibly.
2. Compose base + staging/prod overrides; reverse proxy + TLS; OTel collector; Postgres with volumes/backups.
3. Migration-runner entrypoint/job (gated, idempotent).
4. Secrets wiring via secret store; least-privilege DB role.
5. CI/CD: build → test → container scan → SBOM → push → deploy staging → approval → prod.
6. Health checks + observability dashboards + alerts.
7. Backup/restore/rollback scripts; run the drills in staging.
8. Post-deploy smoke tests.
9. Deploy to staging; validate; deploy pilot; capture feedback.
10. Write runbook + release notes; update ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Reproducible, scanned image with SBOM; no unresolved critical/high CVEs.
- Staging + pilot deployments running behind TLS with health checks green.
- Migration-as-deploy-step executed successfully; backup/restore and rollback drills passed.
- Post-deploy smoke tests green; observability dashboards + alerts live.
- Runbook + release notes published; pilot feedback collected.

## 21. Quality Gate
- [ ] Image builds, scans clean (no critical/high), SBOM produced.
- [ ] Deploy behind reverse proxy + TLS + security headers; health checks green.
- [ ] Migration runs as a controlled, idempotent deploy step; pre-migration backup taken.
- [ ] Backup/restore + rollback drills pass; post-restore reconciliation drift = 0.
- [ ] Secrets from secret store (none in images/repo); admin endpoints network-restricted.
- [ ] Post-deploy smoke tests green; pilot deployed with monitoring + alerts.

## 22. Definition of Done
The platform is deployed to staging and a real pilot behind TLS with proper secrets, controlled migrations, container scanning + SBOM, health checks, full observability, and proven backup/restore/rollback; smoke tests pass; a runbook and release notes exist; pilot users can complete core flows. Ready to plan GA / PHASE-13 backlog.

## 23. Rollback/recovery considerations
Fast image rollback to the previous tag; pre-migration backup as the data anchor; restore procedure tested; inventory recovery via reconcile→rebuild documented in the runbook. Incident response steps (DB down, migration failure, drift detected) documented and rehearsed.

## 24. Final checklist
- [ ] Dockerized runtime + compose/k8s + reverse proxy + TLS + secrets.
- [ ] Controlled migration deploy step + backups.
- [ ] CI/CD + container scanning + SBOM.
- [ ] Health checks + logs/metrics/traces + alerts.
- [ ] Backup/restore/rollback drills passed; smoke tests green.
- [ ] Pilot deployed; runbook + release notes; ADR/CHANGELOG/brain updated.
