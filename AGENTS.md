# AGENTS.md — Operating Manual for WarehousePlatform

This file is the contract for every agent and developer working on this repository. Read it fully before doing anything else. It is authoritative; if any other document contradicts it, fix the contradiction and note it.

---

## 1. Project purpose

Build a professional, **API-First** warehouse & inventory management platform. The ASP.NET Core Web API is the **single source of truth** for all business rules. WPF, .NET MAUI, and Blazor apps are thin consumers of the OpenAPI contract — they never implement inventory rules locally. The end goal is not "CRUD for items and warehouses" but a platform with a reliable movement ledger, reconcilable balances, full traceability, precise permissions, and repeatable deployment.

Project codename **WarehousePlatform** is changeable from one place: `ProductName` in [Directory.Build.props](Directory.Build.props). Do not scatter the name through code.

---

## 2. File-reading order (do this at the start of every session)

1. [AGENTS.md](AGENTS.md) (this file)
2. [.agent/BRAIN.md](.agent/BRAIN.md) — condensed project mind
3. [.agent/STATE.yaml](.agent/STATE.yaml) — machine-readable state
4. [.agent/CURRENT_PHASE.md](.agent/CURRENT_PHASE.md)
5. [.agent/NEXT_ACTIONS.md](.agent/NEXT_ACTIONS.md)
6. [.agent/HANDOFF.md](.agent/HANDOFF.md)
7. The current phase file in [docs/phases/](docs/phases/)
8. The ADRs relevant to the phase, in [docs/decisions/](docs/decisions/)
9. `git status` — review uncommitted changes
10. Run the build/test commands below (section 4), or record clearly why they could not run
11. Confirm code state and memory-file state do not contradict each other

The canonical session bootstrap is [docs/prompts/SESSION_START_PROMPT.md](docs/prompts/SESSION_START_PROMPT.md) (Arabic).

---

## 3. Installed toolchain (authoritative — do not recommend upgrades)

- .NET SDK **10.0.301** (LTS), runtime .NET 10, TFM `net10.0`, C# 14. (SDK 8.0.408 also present.)
- MAUI workloads installed: android, ios, maccatalyst, maui-windows.
- Primary DB: **PostgreSQL 18** (Npgsql EF Core 10 provider). Optional secondary: SQL Server 2025.

If a newer patch exists, staying on the installed SDK is fine and expected. Verify latest patch only at package-pin time. See [docs/research/TECH_STACK_VERIFICATION.md](docs/research/TECH_STACK_VERIFICATION.md).

---

## 4. Build & test commands

Build and test (PHASE-01 onward):

```bash
dotnet restore
dotnet build -warnaserror
# xUnit v3 runs on the Microsoft Testing Platform. Solution-level `dotnet test` mis-discovers
# ("Zero tests ran"); run each test project directly instead (KI-002):
dotnet run --project tests/WarehousePlatform.UnitTests
dotnet run --project tests/WarehousePlatform.ArchitectureTests
dotnet run --project tests/WarehousePlatform.IntegrationTests
```

Migrations (never auto-applied on prod startup — controlled deploy step):

```bash
dotnet ef migrations add <Name> --project <Infra project> --startup-project <Api project>
dotnet ef database update --startup-project <Api project>
```

When you run these, record the exact command and its result in `.agent/SESSION_LOG.md`. **Never claim a command succeeded without running it.** If you cannot run it, say so and why.

---

## 5. Architectural rules

- **Modular Monolith** + Clean/Hexagonal per module. Start monolith; keep module seams clean for possible future extraction. Do not build microservices because they look modern.
- Modules: IdentityAccess, Organizations, Warehouses, Catalog, Inventory, Inbound, InternalOperations, Outbound, Returns, Quality, Replenishment, Reporting, Integrations, Notifications, Audit. Each has Domain / Application / Infrastructure / API-contracts / Tests.
- **Domain never references EF Core or ASP.NET Core.** Separate Domain models, persistence models (where needed), API contracts, generated clients, and UI view models.
- No **Generic Repository** hiding EF Core capabilities. Specialized repositories only where a real Domain meaning exists.
- No empty layers, no single-implementation interfaces "for symmetry", no config for a value that never changes.
- No CQRS / MediatR / Event Bus / any library by reflex — justify each in an ADR before adopting.
- Every external dependency must be justified, supported, and appropriately licensed (see [docs/DEPENDENCIES.md](docs/DEPENDENCIES.md)).

---

## 6. Domain rules (inventory correctness — do not break)

- Stock is an **immutable, append-only Inventory Ledger** plus a **Stock Balance** projection that is reconcilable with, and rebuildable from, the ledger. Never a bare `Quantity` field mutated in place.
- **Posted documents are immutable.** Correct them by reversal or a documented correcting document, never by editing.
- `decimal` for all quantities, prices, and costs (never `double`/`float`), with documented precision (qty `numeric(18,4)`, cost `numeric(18,6)` — see [docs/DATA_ARCHITECTURE.md](docs/DATA_ARCHITECTURE.md)).
- All timestamps stored in **UTC**; display in the user's timezone. Never rely on local machine time.
- **No negative stock** by default; allowed only via an explicit policy and a dedicated permission.
- Serial numbers unique within their defined scope. Lot/serial tracking flag is correctable **before** movements exist; after movements, only via a controlled, audited migration.
- Separate **removal/picking strategy** (FIFO/FEFO/LIFO/closest) from **inventory valuation method**. FIFO picking does not imply FIFO valuation.

---

## 7. API rules

- REST. Controllers for the large public surface; Minimal APIs only for simple internal endpoints (health) or a justified case.
- URL versioning `/api/v1/...`. OpenAPI 3.1 (in-box `Microsoft.AspNetCore.OpenApi`) is the official contract; `WithOpenApi()` is deprecated (ASPDEPR002).
- Unified responses via **Problem Details (RFC 9457)** with a stable machine-readable error code, user message, field details, trace id, correlation id. **Never** return stack traces to clients in production.
- Mandatory **pagination** with a max page size; sorting/filtering/search with hard caps. No open queries that can pull millions of rows.
- **Optimistic concurrency** (row version + ETag/If-Match) on mutable resources. **Idempotency keys** on sensitive ops (post receipt/issue, confirm pick, confirm ship, transfer, adjust, webhook). Same key ⇒ same result, never a duplicate movement.
- Domain events in-module; **Outbox pattern** for reliable external events; signed webhooks with retry/replay/dedupe.
- SDKs are generated from OpenAPI for the WPF/MAUI/Blazor clients. Do not share Domain entities with clients.

Details: [docs/API_GUIDELINES.md](docs/API_GUIDELINES.md).

---

## 8. Security rules

- OWASP API Security Top 10 + OWASP Top 10 are the baseline. Details: [docs/SECURITY_MODEL.md](docs/SECURITY_MODEL.md).
- Auth: consume external OIDC (Authorization Code + PKCE for user apps, Client Credentials for S2S); ASP.NET Core acts as JWT resource server. Do not build OAuth from scratch. Do not adopt Duende (commercial) — use external IdP / OpenIddict (OSS) if self-issuing.
- Authorization: RBAC + permission-based + policy-based + **Organization scope + Warehouse scope + object-level** checks. Never trust a client-supplied `OrganizationId`/`WarehouseId`. Separate view/create/approve/post/reverse permissions ([docs/PERMISSIONS_MATRIX.md](docs/PERMISSIONS_MATRIX.md)).
- No secrets, passwords, keys, or tokens in the repo, ever. Never log passwords/tokens/PII. Access tokens never in browser local storage (Blazor uses BFF/server-side cookie; WPF secure Windows storage; MAUI SecureStorage).
- Tamper-evident **Audit Log**, separate from application log.

---

## 9. Database rules

- PostgreSQL 18 primary; provider-neutral EF Core usage so SQL Server stays a viable option. No provider-specific SQL in Domain.
- Conventions, precision, indexes, constraints, migrations, seeding, backup/restore: [docs/DATA_ARCHITECTURE.md](docs/DATA_ARCHITECTURE.md).
- **Migrations must run from an empty database** and are applied as a controlled deploy step, not auto-run on every prod API startup.
- No soft-delete that hides posted financial/inventory movements.

---

## 10. Documentation rules

- Keep OpenAPI in sync with the code whenever the contract changes.
- Any impactful architectural decision → a new **ADR** in [docs/decisions/](docs/decisions/).
- Deferred work → [docs/BACKLOG.md](docs/BACKLOG.md) with a reason. Known bugs → [docs/KNOWN_ISSUES.md](docs/KNOWN_ISSUES.md). Unconfirmed assumptions → [docs/ASSUMPTIONS.md](docs/ASSUMPTIONS.md).
- Update [CHANGELOG.md](CHANGELOG.md) every session.

---

## 11. How to start a phase

1. Confirm the current phase in `.agent/CURRENT_PHASE.md` and read `docs/phases/PHASE-XX.md` (all 24 sections).
2. Confirm the previous phase passed its Quality Gate.
3. Implement **only** the in-scope items of that one phase, in small, reviewable, reversible steps.
4. Write tests **with** the code, not after. Run related tests, then the full possible suite.

## 12. How to end a phase

Follow [docs/prompts/SESSION_END_CHECKLIST.md](docs/prompts/SESSION_END_CHECKLIST.md). In short: check `git diff`; verify no secrets; run restore/build/tests and record results; update OpenAPI & migrations if changed; verify permissions and org/warehouse scoping; update all memory files and CHANGELOG; write a clear HANDOFF. Do not declare the phase Done unless its Quality Gate passed, with evidence.

## 13. Files to update at end of every session

- `.agent/STATE.yaml`, `.agent/BRAIN.md` (if a rule/decision changed), `.agent/CURRENT_PHASE.md`, `.agent/NEXT_ACTIONS.md`, `.agent/SESSION_LOG.md`, `.agent/HANDOFF.md`
- `CHANGELOG.md`, and any affected `docs/`

---

## 14. Definition of Done (per phase)

A phase is Done only when: it builds with no compiler errors and no new undocumented warnings; related and full-possible tests pass; migrations apply and run from an empty DB; OpenAPI is updated and breaking changes documented; authorization and org/warehouse scoping are verified; memory files are updated; no secrets in the repo; the handoff is clear; and outputs match the phase's requirements. See [docs/QUALITY_GATES.md](docs/QUALITY_GATES.md). PHASE-04 (Inventory Ledger) has an additional, stricter gate.

---

## 15. Golden rule — one phase per session

**Do not execute more than one phase, and do not start implementing a phase's business functionality, without an explicit instruction to do so.** Do not advance to a new phase before the current phase's Quality Gate passes. Keep changes small, reviewable, and reversible. Never mix a broad reformat with a feature change. Do not delete existing code/files before understanding their use and searching for references. Run `git status` before and after work.
