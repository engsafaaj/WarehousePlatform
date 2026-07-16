# PHASE-10 — API Hardening & Release Candidate

## 1. Phase name
API Hardening & Release Candidate.

## 2. Goal
Harden the platform into a release candidate: performance profiling and query optimization, index review, a security review against OWASP API Top 10, load and failure tests, a backup/restore drill, a migration rehearsal from an empty database, an API compatibility review, complete documentation, and a tagged RC.

## 3. Why it comes in this order
Hardening requires the full API surface (04–09) to exist. Optimizing, load-testing, and security-reviewing a partial system wastes effort; the RC gates deployment (PHASE-12).

## 4. Prerequisites
PHASES 01–09 complete and green. A representative dataset for load/perf tests. Staging-like environment for drills.

## 5. In-scope
- **Performance profiling** of hot paths (posting, allocation, reservation, reports) and **query optimization**.
- **Index review** across all modules (missing/duplicate/unused indexes; the ledger/balance/report indexes especially).
- **Security review**: OWASP API Security Top 10 walkthrough using `SECURITY_REVIEW_PROMPT.md`.
- **Load tests** (throughput, latency percentiles under concurrency) on critical endpoints.
- **Failure tests** (DB unavailable, dependency timeout, partial failures, chaos on outbox/webhooks).
- **Backup/restore drill** (Postgres) with data-integrity verification.
- **Migration rehearsal** from an empty DB to the latest schema, timed and verified.
- **API compatibility review** (no unintended breaking changes; versioning correct; OpenAPI diff).
- **Complete documentation** (API reference, operational runbook draft, ADR consolidation).
- Tag the **release candidate**.

## 6. Out-of-scope
- New business features.
- Client apps (PHASE-11) and production deployment (PHASE-12).
- Commercial/SaaS packaging (backlog).

## 7. Affected modules
All modules (cross-cutting hardening). No new business logic; fixes and optimizations only.

## 8. Expected files/projects
- `tests/WarehousePlatform.LoadTests` (k6/NBomber or equivalent) — load scenarios.
- `tests/WarehousePlatform.ResilienceTests` — failure/chaos tests.
- `docs/API_REFERENCE.md` (generated/curated), `docs/RUNBOOK.md` (draft), `docs/PERF_BASELINE.md`, `docs/SECURITY_REVIEW_RESULTS.md`, `docs/RELEASE_NOTES_RC.md`.
- Migration rehearsal script and backup/restore drill script under `scripts/`.

## 9. Domain rules
No new domain rules. Verify existing invariants hold under load and failure: idempotency, optimistic concurrency, non-negative stock, tenant isolation, immutability of ledger. Confirm reconciliation still yields zero drift after load tests.

## 10. Expected API endpoints
No new endpoints. Review the full surface for: consistent versioning `/api/v1`, correct status codes, Problem Details everywhere, pagination limits, ETag/If-Match on concurrent resources, Idempotency-Key on all sensitive ops. Fix inconsistencies (non-breaking; breaking ⇒ new version + ADR).

## 11. Database changes
Index review may add/remove indexes (measured, not speculative). Possibly partition the ledger or add covering indexes for reports. Any change via migration, rehearsed from empty DB. No schema changes to domain semantics.

## 12. Security requirements
Full OWASP API Top 10 pass (API1–API10) with documented results and remediation. Verify: object/function-level authz, tenant/warehouse scope (no leaks under load), mass-assignment protection, rate limiting effective, input validation, secret handling, token storage rules (for upcoming clients), audit completeness, no sensitive data in logs, security headers, TLS config, CORS. Distributed rate limiter if moving beyond single instance.

## 13. Logging & observability
Verify traces/metrics/logs are complete and correlated across all flows; add missing spans/metrics found during profiling. Establish SLO dashboards (latency p50/p95/p99, error rate, saturation). Ensure no PII/secret leakage in logs. Load-test observability overhead measured.

## 14. Test cases
- Load: posting/reservation/allocation/report endpoints meet target throughput and latency percentiles under N concurrent users; no lost updates/double-spend at scale (ledger invariants hold).
- Failure: DB down ⇒ graceful 503 + Problem Details, no data corruption; dependency timeout ⇒ resilience policy triggers; outbox/webhook failures dead-letter and recover.
- Backup/restore: restore from backup reproduces data; reconciliation drift = 0 post-restore.
- Migration rehearsal: empty DB → latest schema succeeds within time budget; seed + smoke pass.
- API compatibility: OpenAPI diff vs previous shows no unintended breaking changes.
- Security: OWASP API Top 10 checks pass; tenant isolation holds under concurrency.
- Full regression suite green.

## 15. Performance considerations
Profile with a representative dataset (millions of ledger rows). Optimize the top offenders (queries, N+1, missing indexes, serialization). Record before/after numbers in `PERF_BASELINE.md`. Define SLOs and confirm the RC meets them. Confirm rebuild/reconcile durations acceptable at scale.

## 16. Migration considerations
Rehearse the full migration from empty DB and time it; document the procedure for PHASE-12's controlled deploy step. Verify all migrations are forward-only and reversible-by-design where feasible; document any irreversible ones. Ensure index changes are safe (concurrent index builds on Postgres).

## 17. Documentation updates
Complete API reference; draft operational runbook; performance baseline; security review results; RC release notes; consolidate ADRs; update `README`. `CHANGELOG.md`, brain files. Ensure OpenAPI is the single source of truth and published.

## 18. Risks
- **Hidden breaking changes** in the API. Mitigation: OpenAPI diff gate.
- **Performance cliffs at scale**. Mitigation: load tests on realistic data + index review.
- **Backup/restore untested** until an incident. Mitigation: the drill this phase.
- **Security gaps** surfacing late. Mitigation: full OWASP pass now, before deployment.
- **Optimization introducing bugs**. Mitigation: full regression suite after each change.

## 19. Step-by-step implementation plan
1. Seed a representative large dataset; establish baseline metrics.
2. Profile hot paths; fix top query/index issues; record before/after.
3. Index review across modules; add/remove with measurement.
4. Build load-test suite; run; verify invariants under concurrency; capture percentiles.
5. Build resilience/failure tests; run chaos on DB/outbox/webhooks.
6. Backup/restore drill + post-restore reconciliation.
7. Migration rehearsal from empty DB, timed.
8. OWASP API Top 10 security review; remediate; document.
9. API compatibility/OpenAPI diff review; fix inconsistencies.
10. Complete docs; tag RC; update ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Documented perf baseline with before/after optimization numbers meeting SLOs.
- Load tests passing at target concurrency with ledger invariants intact.
- Failure tests passing; backup/restore drill successful with zero drift.
- Migration rehearsal timed and documented.
- OWASP API Top 10 results documented with all high/critical remediated.
- OpenAPI diff shows no unintended breaking changes.
- Tagged release candidate.

## 21. Quality Gate
- [ ] SLOs met under load; no lost updates/double-spend at scale.
- [ ] Failure/resilience tests pass; backup/restore drill succeeds with drift = 0.
- [ ] Migration-from-empty rehearsal succeeds within budget.
- [ ] OWASP API Top 10: no unresolved high/critical; tenant isolation holds under concurrency.
- [ ] No unintended breaking API changes (OpenAPI diff clean).
- [ ] Full regression suite green; build `-warnaserror` clean.

## 22. Definition of Done
The platform is a hardened release candidate: profiled and optimized, index-reviewed, security-reviewed against OWASP API Top 10, load- and failure-tested, backup/restore- and migration-rehearsed, API-compatibility-checked, fully documented, and tagged. Ready for PHASE-11 (clients) and PHASE-12 (deployment).

## 23. Rollback/recovery considerations
Backup/restore procedure proven. Migration rehearsal documents forward/rollback steps. Any optimization can be reverted via git if it regresses. RC tag enables clean rollback to a known-good build. Runbook draft documents incident recovery (reconcile→rebuild for inventory).

## 24. Final checklist
- [ ] Profiling + query/index optimization with recorded baselines.
- [ ] Load + failure/resilience tests passing.
- [ ] Backup/restore drill + migration rehearsal done.
- [ ] OWASP API Top 10 security review complete and remediated.
- [ ] API compatibility/OpenAPI diff clean; docs complete.
- [ ] RC tagged; ADR/CHANGELOG/brain updated.
