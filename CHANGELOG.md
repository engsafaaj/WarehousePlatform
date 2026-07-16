# Changelog

All notable changes to WarehousePlatform are recorded here.
Format loosely follows [Keep a Changelog](https://keepachangelog.com/). Dates are UTC.

## [Unreleased]

### PHASE-00 — Discovery, Research & Project Brain — 2026-07-16

Planning-only session. No business functionality, no runnable application code yet.

**Added**
- Project brain: `AGENTS.md`, `.agent/` memory files (BRAIN, STATE, CURRENT_PHASE, NEXT_ACTIONS, SESSION_LOG, HANDOFF).
- Research: `docs/research/` — WMS requirements research, competitor analysis (Odoo, Zoho, Dynamics 365 WM, SAP EWM, Oracle WM, inFlow), tech-stack verification (pinned to installed .NET 10.0.301 LTS).
- Planning docs: charter, product vision, requirements catalog, scope matrix, bilingual AR/EN domain glossary, domain model, architecture, data architecture, API guidelines, security model, permissions matrix, observability, test strategy, DevOps/deployment, quality gates, traceability matrix, risks, assumptions, known issues, dependencies, backlog.
- ADRs: ADR-0001 architecture style (Modular Monolith + Clean/Hexagonal), ADR-0002 database (PostgreSQL 18 primary), ADR-0003 authentication (external OIDC + JWT resource server), ADR-0004 inventory ledger (immutable append-only), ADR-0005 API versioning (URL /api/v1).
- Phase plans `docs/phases/PHASE-00.md` … `PHASE-13.md`.
- Session prompts `docs/prompts/` (Arabic session-start + session-end checklist, plus execution/review/security/bug-fix prompts).
- Root config scaffold: `Directory.Build.props`, `Directory.Packages.props` (Central Package Management), `.editorconfig`.

**Notes**
- Stack pinned to the machine's installed toolchain: .NET SDK 10.0.301, EF Core 10, MAUI workloads (Android/iOS/MacCatalyst/Windows). No upgrade required.
- No build or test run this session — no code exists yet. First runnable build lands in PHASE-01.
