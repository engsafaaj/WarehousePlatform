# Handoff

**From:** Session 001 (PHASE-00, 2026-07-16) → **To:** next agent/developer

## State in one line
The project brain is complete. Repository contains planning/memory artifacts only — **no application code yet**. Stack is pinned to the installed .NET 10.0.301 toolchain.

## What you are inheriting
- A full operating manual ([AGENTS.md](../AGENTS.md)) and machine-readable state ([STATE.yaml](STATE.yaml)).
- Research, requirements, scope, architecture, security, data, test, and DevOps docs under [docs/](../docs/).
- Five accepted ADRs and fourteen phase plans (PHASE-00…13).
- Root scaffold: Directory.Build.props, Directory.Packages.props (Central Package Management), .editorconfig.

## What is NOT done
- No solution, no `src/` projects, no tests, no migrations, no CI.
- Build and test have never run (nothing to build).

## Your first move
1. Run the session-start sequence in [AGENTS.md](../AGENTS.md) §2 (Arabic bootstrap: [docs/prompts/SESSION_START_PROMPT.md](../docs/prompts/SESSION_START_PROMPT.md)).
2. If instructed to proceed, execute **PHASE-01 — Solution Bootstrap** only. Plan: [docs/phases/PHASE-01.md](../docs/phases/PHASE-01.md). First steps: [NEXT_ACTIONS.md](NEXT_ACTIONS.md).
3. Do **not** implement inventory business logic before PHASE-04, and never run more than one phase without an explicit instruction.

## Watch out for
- Keep the Domain free of EF Core/ASP.NET Core from the very first project.
- Confirm the exact latest patch versions when wiring packages (Directory.Packages.props holds the intended baseline).
- Migrations must apply from an empty database; do not wire auto-migrate-on-startup for production.

## Open questions to carry forward
- Client SDK generator: Kiota vs NSwag (decide before PHASE-11).
- Self-hosted OIDC issuance (OpenIddict) — only if required (ADR-0003 sub-decision).
- Tenant isolation refinement — only if SaaS is pursued.
