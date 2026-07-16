# Handoff

**From:** Session 014 (live pilot deployment + clients, 2026-07-16) → **To:** next agent/developer

## State in one line
**The platform is LIVE and fully functional** at http://warehousepro.runasp.net (SQL Server), with a self-issued pilot login and all three clients wired to it (Blazor verified end-to-end). Sample data is seeded.

## The live pilot (how to use / redeploy)
- **URL:** http://warehousepro.runasp.net · **DB:** SQL Server (migrated: schema + append-only trigger + seeded permissions).
- **Login:** `POST /api/v1/auth/token` `{username,password}` → JWT. Pilot creds `admin` / `WarehousePilot#2026` (host-only in `deploy/pilot-secrets.env`, gitignored).
- **Auth mode:** symmetric-key JWT (`Jwt:SigningKey` set) — ADR-0016. `AddWarehouseSecurity` validates HS256; `/auth/token` exists only when the key is configured. GA → external OIDC (ADR-0003): drop the key, set `Jwt:Authority`.
- **Redeploy:** `bash deploy/webdeploy.sh` (publish → `deploy/make-appsettings.py` injects prod config from gitignored secrets → migrate → WebDeploy AppOffline). Needs `constring.txt`, `deploy/pilot-secrets.env`, `*.publishSettings` (all gitignored) + Web Deploy V3 + the `kiota`/`dotnet` tooling on a Windows box.
- **Clients:** default base URL = the live API; log in via username/password (`PilotAuth.LoginAsync` in the SDK). Run: Blazor `dotnet run --project clients/WarehousePlatform.BlazorApp` (browser); WPF `dotnet run --project clients/WarehousePlatform.Wpf`; MAUI `dotnet build clients/WarehousePlatform.Maui -p:MauiTargets=net10.0-windows10.0.19041.0`.

## Watch-outs
- **TLS:** URL is `http://` — add TLS at the edge before real use.
- **Pilot auth is not GA:** shared credential + symmetric key are pilot-only.
- **Integration tests need `-parallel none`** on a memory-constrained machine (`dotnet run --project tests/WarehousePlatform.IntegrationTests -- -parallel none` → 114/0-fail); default parallel is fine in CI. Individual classes run fine either way.
- Don't commit secrets: `constring.txt`, `*.publishSettings`, `deploy/pilot-secrets.env`, `appsettings.Production.json`, `publish_output/` are gitignored.

## Prior state (all planned phases 00–13 complete)
**All planned phases (00–13) are complete.** The platform is a piloted, deployment-ready, API-first
inventory system with thin prototype clients, a SQL Server deployment path, and a published post-pilot
roadmap. There is **no further phase to execute** — future work is infra-gated close-out and promoting
roadmap items into new scoped phases.

## What PHASE-13 delivered
- **[docs/ROADMAP.md](../docs/ROADMAP.md)** — 16 post-pilot backlog items in **waves A–E** with a dependency
  graph, out-of-scope marking, and the item→scoped-phase **promotion process**. Documentation only; no code.

## The whole program (for orientation)
- 01–04 foundation + the critical **immutable ledger + rebuildable balances** (MovementEngine is the single posting path).
- 05–09 inbound, internal ops, outbound, returns/quality/traceability, replenishment/reporting/integrations (outbox + signed webhooks).
- 10 RC hardening (OWASP review, reconcile invariants). 11 thin client prototypes (Kiota SDK). 12 deployment (SQL Server provider switch + controlled migrate). 13 roadmap.

## What remains (only on explicit instruction)
1. **Infra-gated close-out** ([NEXT_ACTIONS.md](NEXT_ACTIONS.md)): PHASE-12 image build/scan/SBOM, SQL Server migrate-from-empty + trigger validation, WebDeploy, TLS, backup/restore/rollback drills, pilot; PHASE-11 live OIDC/E2E + device MAUI heads.
2. **Promote a roadmap item** into a new `PHASE-XX` (24-section plan + ADR) per ROADMAP.md's process.

## Don't regress
- RC gate: root `dotnet build -warnaserror` clean; server suite **150 pass / 3 Docker-gated skips**; client SDK smoke **6 pass**.
- Core invariants: immutable ledger, tenant isolation, idempotency, provider-neutral EF; two migration sets in lockstep with the model.
- Secrets never in the repo (`.env`, certs, `constring.txt`, `*.publishSettings` gitignored).

## How to build & test
```bash
dotnet build -warnaserror
dotnet run --project tests/WarehousePlatform.UnitTests          # 30 pass
dotnet run --project tests/WarehousePlatform.ArchitectureTests  # 9 pass
dotnet run --project tests/WarehousePlatform.IntegrationTests   # 114 (111 pass + 3 Docker skips)
```

## Your first move
1. Session-start sequence in [AGENTS.md](../AGENTS.md) §2; confirm the gate + suite green.
2. If instructed: close an infra-gated item, or promote a ROADMAP item into a scoped phase — one phase only, on explicit instruction. Otherwise there is nothing to build.

## Note for the maintainer
Sessions 011–013 (PHASES 11, 12, 13) are **uncommitted** in the working tree. Review `git status`; commit when ready (the assistant did not commit — no instruction to).
