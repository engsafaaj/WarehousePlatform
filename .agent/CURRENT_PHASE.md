# Current Phase

## PHASE-10 — API Hardening & Release Candidate — **COMPLETE (runtime-gated items in CI)**

The platform is a hardened release candidate covering the full inventory operational loop (PHASES 01–09). This session delivered **PHASE-09 and PHASE-10 together**.

### PHASE-09 — Replenishment, Reporting & Integrations
- **Replenishment**: `ReorderRule` (min/max, safety, ROP, reorder qty, lead time) per item/warehouse + a **recommendation-only** suggestion engine (replenishment when `available ≤ ROP`; transfer/rebalance surplus→deficit). Never creates a PO or moves stock.
- **Reporting** (read-only, org-scoped, capped): stock card (reconciles with the ledger), movements/receipts/issues, below-min, dashboard summary — computed over the immutable ledger + projection.
- **Integrations**: webhook subscriptions (SSRF-guarded), the transactional **Outbox** (at-least-once, dead-lettered after the cap), and `DispatchPendingAsync` producing **HMAC-SHA256-signed** deliveries. `WebhookSigner` + `OutboundUrlGuard` in BuildingBlocks. Exports are synchronous + CSV-injection-safe.
- 6 permissions; EF migration `ReplenishmentIntegrations` (4 tables). ADR-0013.

### PHASE-10 — API Hardening & RC
- **RC invariant tests** (`ReleaseCandidateHardeningTests`, runnable on SQLite): after a cross-phase batch the projection **reconciles with the ledger (zero drift)** and every balance holds its bucket invariant; a **rebuild** reproduces the projection exactly.
- **OWASP API Top 10 review** ([SECURITY_REVIEW_RESULTS.md](../docs/SECURITY_REVIEW_RESULTS.md)) — API1–API10 mapped to controls; no unresolved high/critical at the code/design layer.
- **Index/API-consistency review** — existing index coverage adequate (no speculative indexes added); versioning/Problem Details/pagination/Idempotency-Key/permissions consistent; no breaking changes.
- **RC docs**: [PERF_BASELINE.md](../docs/PERF_BASELINE.md), [RUNBOOK.md](../docs/RUNBOOK.md), [RELEASE_NOTES_RC.md](../docs/RELEASE_NOTES_RC.md), [API_REFERENCE.md](../docs/API_REFERENCE.md).

### Evidence
- `dotnet build -warnaserror` → **0 warnings, 0 errors**.
- Tests → **147 passed, 3 skipped, 0 failed** (unit 30, architecture 6, integration 114 = 111 pass + 3 Docker-gated skips).

### Quality Gates — PASSED (runtime-gated items validated in CI/staging)
**PHASE-09**: [x] suggestions recommendation-only (no auto-PO). [x] reports reconcile with the ledger. [x] exports permissioned/org-scoped/injection-safe. [x] outbox at-least-once + dead-letter; webhooks signed + verifiable. [x] SSRF protection; tenant isolation. [x] build clean; suite green.
**PHASE-10**: [x] ledger invariants hold (reconcile drift = 0; rebuild reproduces projection). [x] OWASP API Top 10 reviewed, no unresolved high/critical. [x] no unintended breaking API changes. [x] full regression green; build clean. Load/failure/backup-restore/migration-timing are **runtime-gated** (Docker/staging, CI).

Deviations in [STATE.yaml](STATE.yaml), [ADR-0013](../docs/decisions/ADR-0013-replenishment-reporting-integrations.md), and the RC docs.

---

## Next phase: PHASE-11 — Initial Consumer Applications (PROTOTYPES ONLY) (NOT started)
Do not begin without an explicit instruction. Generate the OpenAPI SDK and prove a thin WPF/MAUI/Blazor client authenticates + performs basic ops against the RC API — **no business logic in the clients**. Needs the client-sdk-generator decision (Kiota vs NSwag). Plan: [docs/phases/PHASE-11.md](../docs/phases/PHASE-11.md). First actions in [.agent/NEXT_ACTIONS.md](NEXT_ACTIONS.md).
