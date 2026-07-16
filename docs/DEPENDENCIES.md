# WarehousePlatform — Dependency Inventory

Status: PHASE-00 baseline. Date: 2026-07-16. Owner: Principal Architect.
Rule: **every external dependency must be justified.** Versions are pinned via Central Package Management (`Directory.Packages.props`). No floating versions. A dependency not listed here does not enter the solution without an entry (and, for heavy patterns, an ADR).

Versions reflect the pinned stack; patch drift within the pinned minor (`x`) is acceptable under CPM. License column is the OSS license as of 2026-07-16.

---

## 1. Runtime / framework

| Package / tool | Version | Purpose | License | Justification |
|----------------|---------|---------|---------|---------------|
| .NET runtime / SDK | 10.0.301 (LTS) | Platform, C# 14 | MIT | Pinned, installed, LTS to 2028-11-14. Foundation. |
| ASP.NET Core | 10.x | Web/API host, minimal APIs, auth middleware, rate limiting, in-box OpenAPI | MIT | API-First host; in-box OpenAPI 3.1 removes a dep. |
| Microsoft.AspNetCore.OpenApi | 10.x | Generate OpenAPI 3.1 document (in-box) | MIT | Contract is the product (ADR-0005); no Swashbuckle needed for generation. |
| Microsoft.EntityFrameworkCore | 10.x | ORM, migrations, change tracking, concurrency tokens | MIT | Provider-neutral data access (ADR-0002). |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.x | Postgres 18 provider (primary) | PostgreSQL (BSD-like) | Primary DB (ADR-0002); `xmin` concurrency, `numeric`, filtered indexes. |
| Microsoft.EntityFrameworkCore.SqlServer | 10.0.x | SQL Server 2025 provider (optional secondary) | MIT | Optional deployment target (ADR-0002); kept behind provider-neutral usage. |
| Microsoft.EntityFrameworkCore.Design | 10.x | `dotnet ef` migrations tooling (build/dev only) | MIT | Controlled migration workflow (DevOps §4). |

## 2. Observability & API cross-cutting

| Package / tool | Version | Purpose | License | Justification |
|----------------|---------|---------|---------|---------------|
| OpenTelemetry (.NET) | 1.16.x | Traces/metrics/logs, OTLP export | Apache-2.0 | Deployment gate requires working traces/metrics; vendor-neutral. |
| OpenTelemetry.Instrumentation.AspNetCore / .Http / EFCore | 1.16.x (aligned) | Auto-instrument request, outbound, DB spans | Apache-2.0 | RED metrics + DB span visibility with minimal code. |
| Problem Details (RFC 9457) | in-box ASP.NET Core (`AddProblemDetails`) | Standard error responses | MIT | Pinned architecture requires RFC 9457; no extra dep. |
| Rate limiting | in-box ASP.NET Core `RateLimiter` middleware | Throttle sensitive endpoints | MIT | Native platform feature — no third-party limiter. |
| Health checks | in-box `Microsoft.Extensions.Diagnostics.HealthChecks` | `/health/live`, `/health/ready` | MIT | Deployment gate requirement; in-box. |

## 3. Authentication / authorization

| Package / tool | Version | Purpose | License | Justification |
|----------------|---------|---------|---------|---------------|
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.x | JWT resource-server validation (issuer/audience/signature) | MIT | Consume external OIDC (ADR-0003); do not build OAuth. |
| Keycloak | 26 (dev) | Dev-time OIDC provider (external process, not a NuGet dep) | Apache-2.0 | Standard OIDC for Authorization Code+PKCE / Client Credentials in dev. |
| OpenIddict | latest OSS (conditional) | Self-issue tokens **only if** no external IdP available | Apache-2.0 | OSS fallback (ADR-0003); avoids commercial cost. Not adopted unless needed. |

## 4. Testing

| Package / tool | Version | Purpose | License | Justification |
|----------------|---------|---------|---------|---------------|
| xUnit v3 | 3.2.x | Test framework | Apache-2.0 | v3 async lifetime, parallelism control (TEST_STRATEGY). |
| Testcontainers (.NET) | 4.13.x | Real Postgres 18 (+ SQL Server subset) in integration/DB tests | MIT | No in-memory/SQLite for DB behaviour (TEST_STRATEGY R3). |
| ArchUnitNET | latest pinned | Architecture/layering/boundary tests | Apache-2.0 | NetArchTest rejected (stale/2021); enforces Clean/Hexagonal. |
| Microsoft.AspNetCore.Mvc.Testing (`WebApplicationFactory`) | 10.x | In-process API functional tests | MIT | API tests without a deployed host. |
| BenchmarkDotNet | latest pinned | Micro performance benchmarks (hot paths) | MIT | PERF baselines (ledger post, balance query). |
| Load tool: k6 **or** NBomber | pending ADR | Load testing (staging) | AGPL-3.0 (k6) / Apache-2.0 (NBomber) | Choice pending ADR; NBomber if we want in-.NET, k6 if standalone. License noted (k6 AGPL affects redistribution, not internal use). |

## 5. Build / supply chain

| Package / tool | Version | Purpose | License | Justification |
|----------------|---------|---------|---------|---------------|
| Central Package Management (`Directory.Packages.props`) | in-box MSBuild/NuGet | Single source of pinned versions | MIT | No floating/conflicting versions across projects. |
| Aspire | 13.x | Dev-time orchestration (AppHost) — **not a runtime dep** | MIT | Local multi-service dev only (ASSUMPTIONS A-11). |
| SBOM generator (CycloneDX/SPDX) | pinned | Supply-chain manifest per image | Apache-2.0 | Deployment gate requires SBOM. |
| Container scanner (Trivy / Grype) | pinned | Image CVE scan | Apache-2.0 | Pipeline stage 11. |
| Client SDK generator: **Kiota** or **NSwag** | pending ADR | Generate typed clients from OpenAPI | MIT | API-First (ADR-0005); choice deferred to PHASE-11 ADR (ASSUMPTIONS A-13). |

## 6. Optional / conditional (not from start)

| Package / tool | When adopted | Purpose | License | Note |
|----------------|--------------|---------|---------|------|
| Redis (StackExchange.Redis) | only on measured need | Distributed cache / idempotency at scale | Redis license (RSALv2/SSPL) — client lib MIT | ASSUMPTIONS A-12; DB-first. ADR required to adopt; note server license before deploying Redis. |
| Message broker client (RabbitMQ/Kafka) | only if outbox→broker needed | External event transport beyond DB outbox | Apache-2.0 (typical) | BACKLOG; outbox lives in DB first. ADR to adopt. |
| Object storage SDK (S3/Azure Blob) | when attachments needed | Store labels/evidence/docs | Apache-2.0 / MIT | ASSUMPTIONS A-14; behind a port. |

---

## 7. Explicitly REJECTED dependencies

| Rejected | Reason |
|----------|--------|
| **Duende IdentityServer** | Commercial license / cost for production use. We consume external OIDC (Keycloak) and fall back to OpenIddict (OSS) if self-issuing is ever required (ADR-0003). |
| **NetArchTest** | Stale (last meaningful release ~2021), unmaintained relative to .NET 10. Replaced by ArchUnitNET. |
| **MediatR / CQRS framework (by default)** | Adds indirection with no proven need in a modular monolith; often licensing/maintenance concerns. Not adopted unless a specific module justifies it in an ADR (ADR-0001). |
| **Event bus / broker (by default)** | In-module domain events + DB outbox cover current needs. A broker is deferred (BACKLOG) and requires an ADR. |
| **AutoMapper (by default)** | Hand-mapping is explicit and testable at this scale; reflection-based mapping hides contract changes. Reconsider only if mapping volume proves it. |
| **In-memory / SQLite EF provider for DB behaviour tests** | Diverges from Postgres semantics (concurrency, decimal scale, filtered indexes). Testcontainers used instead (SQLite allowed only for trivial local scratch, never as prod or as behaviour-test oracle). |

Any addition to this inventory is itself a reviewable change and, for heavy runtime patterns, requires an ADR.
