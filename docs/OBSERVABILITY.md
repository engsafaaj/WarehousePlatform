# WarehousePlatform — Observability & Operations

> Status: Baseline · Last updated: 2026-07-16 · Owner: Platform Engineering
> Telemetry: **OpenTelemetry 1.16** — logs + metrics + traces, one SDK, exported to a collector (Aspire dashboard in dev, OTLP → backend in prod).

---

## 1. Principles

1. **One correlation story.** A request carries a W3C `traceId` and a `correlationId` from the client edge, through API → Application → Infrastructure → DB, and onto emitted domain events / outbox / webhooks.
2. **Three signals, correlated.** Logs, metrics, traces share `traceId`/`spanId` so you pivot between them.
3. **No secrets, no PII in telemetry.** Ever. (See §3 field rules.)
4. **Everything shipped via OTEL SDK** (no bespoke logging pipelines). `WarehousePlatform.ServiceDefaults` wires OTEL, health checks, and resilience for every host.

---

## 2. Structured logging

- Structured (JSON) logs via `ILogger` → OTEL log exporter. No string-concatenated messages; use message templates.
- **Standard fields on every log scope:**

| Field | Source | Notes |
|---|---|---|
| `correlationId` | client header `X-Correlation-Id` or generated | propagated everywhere |
| `traceId` / `spanId` | OTEL activity | for pivot |
| `organizationId` | resolved tenant | tenant filter in queries |
| `warehouseId` | request context | when applicable |
| `userId` (`sub`) | JWT | **never** the token itself |
| `clientApp` | JWT / user-agent | e.g. `wpf/3.2.1` |
| `requestId` | ASP.NET trace id | |
| `route` / `httpMethod` / `statusCode` | request | |
| `errorCode` | ProblemDetails `code` | on failures |

- **Forbidden in logs:** passwords, tokens/JWTs, API keys, full card/PII, request bodies of auth endpoints. A redaction processor scrubs known-sensitive keys before export.
- **Log levels:**

| Level | Use |
|---|---|
| Trace/Debug | dev only; off in prod by default |
| Information | request completed, business op posted, job started/finished |
| Warning | retryable failures, concurrency conflicts, degraded dependency |
| Error | unhandled failures, failed jobs/webhooks after retries, reconciliation drift |
| Critical | data-integrity risk, outbox stalled, DB unreachable |

- **Retention (guidance):** hot searchable logs 30 days; warm 90 days; audit log is separate and retained per compliance (7 y, DATA_ARCHITECTURE §5.4). Sampling: 100% of errors/warnings; info logs may be sampled under load; traces sampled (parent-based, e.g. 10% baseline, 100% on error).

---

## 3. Metrics catalog

Exposed via OTEL metrics (OTLP). RED (Rate/Errors/Duration) for the API + domain-specific gauges.

| Metric | Type | Labels | Why it matters |
|---|---|---|---|
| `http.server.request.duration` | histogram | route, method, status | p50/p95/p99 latency SLOs |
| `http.server.requests` | counter | route, status | throughput + error rate |
| `http.server.errors` | counter | route, errorCode | 4xx/5xx breakdown by stable code |
| `inventory.ledger.appends` | counter | org, warehouse, movementType | inventory ops throughput |
| `inventory.posting.duration` | histogram | operation (receipt/issue/adjust) | posting latency |
| `outbox.pending` | gauge | module | **outbox lag** — unpublished messages |
| `outbox.dispatch.duration` | histogram | module | dispatcher health |
| `outbox.failed` | counter | module | poison messages |
| `webhook.delivery.attempts` | counter | subscription, result | delivery success/failure |
| `webhook.delivery.retries` | counter | subscription | retry pressure |
| `job.executions` | counter | jobType, result | background job health |
| `job.duration` | histogram | jobType | slow jobs |
| `reconciliation.drift.count` | gauge | org, warehouse | **ledger vs balance mismatches** — should be 0 |
| `reservation.open` | gauge | org, warehouse | stuck reservations |
| `idempotency.replays` | counter | operation | duplicate-request rate |
| `auth.denied` | counter | reason (scope/permission) | authz anomalies / attacks |
| `db.connections.active` | gauge | pool | saturation |

**Key SLO signals:** request latency p95/p99, 5xx error rate, `outbox.pending` (lag), `reconciliation.drift.count` (integrity), `job.executions{result=failed}`.

---

## 4. Tracing

- One trace per request; spans across layers:

```mermaid
graph LR
    C[Client<br/>correlationId] --> A[API span<br/>controller.action]
    A --> AP[Application span<br/>use case: PostReceipt]
    AP --> IF[Infrastructure span<br/>repo/outbox]
    IF --> DB[(DB span<br/>EF Core / npgsql)]
    AP --> OB[Outbox write span]
    OB -.dispatched later.-> WH[Webhook delivery span<br/>same correlationId]
```

- Instrumented: ASP.NET Core, HttpClient (outbound/webhooks), EF Core/Npgsql, and **manual spans** around each use case (`ActivitySource` per module) and around outbox dispatch + job execution.
- Span attributes carry `organizationId`, `warehouseId`, `operation`, `errorCode` (never PII/secrets).
- Baggage propagates `correlationId` so async work (outbox → webhook) links back to the originating request trace.

---

## 5. Health checks

Three endpoints (Minimal APIs), used by orchestrator + load balancer:

| Endpoint | Purpose | Includes |
|---|---|---|
| `/health/live` | liveness — is the process up? | process only; **no dependencies** (so a DB blip doesn't kill the pod) |
| `/health/ready` | readiness — can it serve traffic? | DB, cache, migrations-applied check |
| `/health/deps` | detailed dependency view (auth'd) | per-dependency status + latency |

| Health check | Target | Degraded / Unhealthy signal |
|---|---|---|
| `db` | Postgres connectivity + simple query | timeout/error → unhealthy (not ready) |
| `cache` | Redis ping | error → degraded (app can run) |
| `migrations` | pending-migrations = 0 | pending → unhealthy (deploy misconfig) |
| `outbox` | `outbox.pending` under threshold + dispatcher heartbeat | stalled → degraded, alert |
| `background-jobs` | worker heartbeat + last-run recency | stale → degraded, alert |
| `idp` | JWKS reachable | error → degraded (cached keys still valid) |

Liveness stays dependency-free on purpose; readiness gates traffic; `/health/deps` is for humans/dashboards and requires auth.

---

## 6. Alerting hooks

| Condition | Signal | Severity |
|---|---|---|
| `reconciliation.drift.count > 0` | ledger/balance mismatch | **critical** — page on-call |
| `outbox.pending` above threshold for N min | events not leaving system | high |
| `job.executions{result=failed}` spike or a job hasn't run | background health | high |
| `webhook.delivery.attempts{result=failed}` sustained | integration broken | medium (notify subscriber owner) |
| 5xx error rate > SLO | API health | high |
| p99 latency > SLO | performance | medium |
| `auth.denied` spike | possible attack / misconfig | medium (security) |
| `migrations` unhealthy after deploy | bad deploy | high |

Alerts are metric-threshold based (backend alertmanager), enriched with `traceId`/`correlationId` links so responders jump straight to the trace + logs. Failed jobs and webhooks also write an **Error** log and, where user-facing, a Notification.

---

## 7. Correlation-ID propagation (end to end)

| Hop | Behavior |
|---|---|
| Client (WPF/MAUI/Blazor) | generates `X-Correlation-Id` (uuid) per user action; sends on every request |
| API edge | if header absent, generate; attach to log scope + trace baggage |
| Application/Infrastructure | flows via `Activity.Current` baggage |
| Domain events / Outbox | `correlationId` stored on the outbox/event row |
| Webhooks | emitted as `X-Correlation-Id` header + in payload |
| ProblemDetails | returned to client as `correlationId` (API_GUIDELINES §4.2) |

Result: a single id ties a user's click in WPF to the ledger append, the outbox row, and the downstream webhook delivery — across the async boundary.

---

## 8. Dev vs prod

| Aspect | Dev | Prod |
|---|---|---|
| Telemetry sink | **Aspire dashboard** (live traces/logs/metrics) | OTLP → collector → backend (e.g. Prometheus/Tempo/Loki or vendor) |
| Sampling | 100% | parent-based, error-biased |
| Log level | Debug | Information |
| Health | Aspire-orchestrated | orchestrator/LB probes |
| Correlation | same model | same model |

Aspire is dev-time only (ARCHITECTURE §6); the OTEL instrumentation is identical in both, only the exporter/config differ — no code changes between environments.
