# WarehousePlatform

> Project codename. Changeable from one place: `ProductName` in [Directory.Build.props](Directory.Build.props). Do not hardcode the name across the codebase.

A professional, API-First warehouse & inventory management platform. The ASP.NET Core Web API is the single source of truth for all business rules; WPF, .NET MAUI, and Blazor clients are thin consumers of the OpenAPI contract and never implement inventory logic locally.

## Status

**PHASE-00 — Discovery, Research & Project Brain (complete).** This repository currently contains planning and memory artifacts only. No runnable application code yet. Implementation starts at PHASE-01.

## Stack (pinned to the installed toolchain)

| Area | Choice |
|---|---|
| Runtime | .NET 10 (SDK **10.0.301**, LTS) · C# 14 |
| API | ASP.NET Core 10, in-box OpenAPI 3.1, URL versioning `/api/v1` |
| Data | EF Core 10 · **PostgreSQL 18** primary (Npgsql) · SQL Server 2025 optional |
| Auth | External OIDC + JWT resource server (Keycloak in dev; OpenIddict if self-issuing) |
| Dev orchestration | Aspire 13.x (dev-time only) |
| Observability | OpenTelemetry 1.16 (logs, metrics, traces) |
| Testing | xUnit v3 · Testcontainers · ArchUnitNET |
| Clients | WPF (Windows) · MAUI (Android/iOS/MacCatalyst/Windows) · Blazor Web App (BFF) |

Full verification with sources: [docs/research/TECH_STACK_VERIFICATION.md](docs/research/TECH_STACK_VERIFICATION.md).

## Core principles (non-negotiable)

- The API owns business rules. Clients never compute inventory outcomes.
- Inventory is an **immutable ledger** + a reconcilable **stock balance** projection — never a bare `Quantity` field.
- Posted documents are corrected by reversal, never edited.
- `decimal` for all quantities/prices/costs. UTC storage, display in user timezone.
- No secrets in the repo. Never trust a client-supplied `OrganizationId`/`WarehouseId`.

## Where to start (for any new agent or developer)

1. Read [AGENTS.md](AGENTS.md) — operating rules and file-reading order.
2. Read [.agent/BRAIN.md](.agent/BRAIN.md) — the condensed project mind.
3. Read [.agent/STATE.yaml](.agent/STATE.yaml) — machine-readable current state.
4. Follow [docs/prompts/SESSION_START_PROMPT.md](docs/prompts/SESSION_START_PROMPT.md).

## Documentation map

- Planning: [docs/](docs/) — charter, vision, requirements, scope, domain model, architecture, security, tests, DevOps.
- Decisions: [docs/decisions/](docs/decisions/) — ADR-0001 … ADR-0005.
- Phases: [docs/phases/](docs/phases/) — PHASE-00 … PHASE-13.
- Research: [docs/research/](docs/research/).
