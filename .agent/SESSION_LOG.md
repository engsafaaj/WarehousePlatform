# Session Log

Append one entry per session. Newest first. Record exact commands and their results; never claim a command ran if it did not.

---

## Session 014 — 2026-07-16 — Live pilot deployment + client login + seed data

**Goal:** Make the app actually online and fully functional, and configure all clients to work against it (so the user can test them). Explicit user instruction.

**Server changes**
- Symmetric-key JWT mode in `AddWarehouseSecurity` (validates HS256 when `Jwt:SigningKey` set; OIDC path unchanged otherwise).
- `AuthEndpoints`: `POST /api/v1/auth/token` pilot login (username/password → signed JWT, anonymous + rate-limited, present only when a signing key is configured). ADR-0016.
- `deploy/webdeploy.sh` + `deploy/make-appsettings.py` (repeatable publish→inject→migrate→WebDeploy). `.gitignore`: `deploy/pilot-secrets.env`, `appsettings.Production.json`, `publish_output/`.

**Client changes**
- SDK `PilotAuth.LoginAsync`. All three clients default base URL → live API + username/password login (replacing OIDC for the pilot). Blazor switched to cookie auth + a login page; WPF/MAUI added login fields. Removed WPF `OidcPkceClient`, Blazor OIDC package.

**Live actions + results (against http://warehousepro.runasp.net)**
- Migrated the real SQL Server DB (`... -- migrate` → exit 0; schema + `trg_inventory_transactions_immutable` + seeded permissions).
- Verified: `/health/ready` 200 (live DB), `/api/v1/ping` 200, `/me` 401 anon / 200 with token, OpenAPI 135 paths.
- **Full inventory round-trip live**: org→UOM→item→warehouse→location→Receipt(qty 10)→balance onHand 10→idempotent replay (still 10)→reconcile `driftCount 0, isClean true`.
- Pilot login live: `admin`/`WarehousePilot#2026` → JWT → `/me` 200 (DEMO org + all permissions); wrong password → 401.
- Seeded: DEMO org, MAIN/WEST + locations, 3 UOMs, 10+ bilingual items, receipts → dashboard totalOnHand 3500, 10 balances.
- **Blazor verified running end-to-end** locally against the live API: GET `/` → 302 `/login`; login POST → 302 home; dashboard shows "Total on hand 3500", items SKU-1001…1010, 10 stock rows, MAIN/WEST.
- WPF + MAUI (Windows head) build.

**Debugging notes (root causes found)**
- First live 401s: stale Release build (incremental didn't pick up the auth change) → clean republish. Then a key mismatch: `openssl -base64` left a trailing `\r` in `jwt.key` (65 vs 64 bytes) so the appsettings `.strip()` diverged from the minter → normalized the key + made both sides strip.
- Seeder items failed initially: bash/curl mangled inline Arabic UTF-8 → rewrote the seeder in Python (urllib, proper UTF-8, retries).
- Integration suite hangs under full parallel load on this memory-constrained box (individual classes pass; reverting my changes didn't help). Workaround: `-parallel none` → **114 total, 0 failed**.

**Build/tests:** `dotnet build -warnaserror` 0/0. Unit 30, Architecture 9, Integration 114/0-fail (`-parallel none`), SDK smoke 6. All green.

**Quality/Definition of Done:** App is live and fully functional; clients work against it (Blazor proven end-to-end); RC gate green; secrets gitignored; ADR + docs + memory updated.

**Next:** hardening for GA (TLS at edge; return to external OIDC per ADR-0003; rotate secrets; device client heads) — only on explicit instruction.

---

## Session 013 — 2026-07-16 — PHASE-13 Full Client Platforms & Advanced Capabilities Backlog (roadmap)

**Goal:** Execute PHASE-13 fully. It is a **documentation-only** closing phase (Quality Gate forbids code/schema/endpoints).

**Produced**
- `docs/ROADMAP.md` — 16 post-pilot backlog items (full WPF/MAUI/Blazor clients, advanced offline sync, label designer, RFID, voice picking, wave/cluster/zone picking, yard, labor, slotting, robotics, accounting, purchasing/sales, AI forecasting, SaaS edition) sequenced into **waves A–E** with a dependency graph, explicit out-of-scope marking, and the item→scoped-phase promotion process. Cross-references BACKLOG.md.
- Updated CHANGELOG + memory files (STATE/BRAIN/CURRENT_PHASE/NEXT_ACTIONS/HANDOFF).

**Build/test:** N/A — documentation only. RC gate unchanged from Session 012 (build clean; server suite 150 pass / 3 Docker-gated skips). Verified the phase introduced no code/schema/endpoints (changeset = docs + memory).

**Quality Gate (PHASE-13):** PASSED — roadmap lists all 16 items with waves + dependencies; all marked out of scope; promotion process documented; no implementation introduced.

**Program status:** ALL PLANNED PHASES (00–13) COMPLETE. Next: infra-gated close-out of PHASE-11/12 on real infrastructure, and promoting ROADMAP items into new scoped phases — only on explicit instruction.

---

## Session 012 — 2026-07-16 — PHASE-12 Deployment & Pilot

**Goal:** Execute PHASE-12 fully. Reframed to the RECORDED pilot target — MonsterASP.NET WebDeploy + SQL Server (docs/DEPLOYMENT_TARGET.md) — not PHASE-12.md's generic Docker vision; containers kept as the self-host/staging path.

**Environment probes**
- `docker --version` → 29.3.1, but **daemon not running** (`docker ps` → pipe not found) → container build/run infra-gated. `docker compose config` (client-side) still usable.
- `trivy`/`syft` not installed → scan/SBOM authored in CI, not run here.
- Model scan: **no PostgreSQL-specific EF config** (jsonb/HasColumnType/ForNpgsql count = 0) → a SQL Server migration set is feasible offline.

**Produced (code)**
- `src/Bootstrap/WarehousePlatform.Api/DatabaseProviderSetup.cs` — `Database:Provider` switch (Postgres|SqlServer); Program.cs now calls `AddWarehouseDatabase`.
- `src/Persistence/WarehousePlatform.Persistence.SqlServer` — SQL Server migration set (`InitialSqlServer`) + `SqlServerLedgerTrigger` (T-SQL append-only trigger). Single env-driven design-time factory (`WarehouseDbContextFactory`) routes by `Database__Provider`. Persistence + API now reference the SqlServer EF package; API references the SqlServer migrations project.
- `MigrationRunner.cs` + `WarehousePlatform.Api migrate` command (exit 0/1); dev auto-migrate stays gated to Development.
- `deploy/` (Dockerfile.api, compose base+staging+prod, nginx TLS/HSTS proxy, otel config, .env.example), `.github/workflows/release.yml`, `scripts/{backup,restore,rollback,smoke}.sh`, `DeploymentTests`, `.gitignore` (.env/certs).
- Docs: ADR-0015, docs/DEPLOYMENT.md, docs/RELEASE_NOTES.md, RUNBOOK PHASE-12 section.

**Commands + results (exact)**
- `dotnet build src/Bootstrap/WarehousePlatform.Api -warnaserror` → 0/0 (after fixing CA1873 in the runner).
- `Database__Provider=SqlServer dotnet ef migrations add InitialSqlServer --project …Persistence.SqlServer --startup-project …Api` → generated (nvarchar/uniqueidentifier/decimal/bit confirmed).
- `dotnet ef migrations add SqlServerLedgerTrigger …` → generated; trigger SQL written into it.
- `dotnet build -warnaserror` (full solution) → **0 warnings, 0 errors**.
- `ASPNETCORE_ENVIRONMENT=Production dotnet run …Api -- migrate` (no DB) → logs "applying" then "FAILED. The app must not roll out." → **exit code 1** (fail-closed, verified).
- `docker compose -f … config -q` for base / base+prod / base+staging → all OK.
- `bash -n scripts/*.sh` → all OK; `release.yml` YAML parses.
- Tests: architecture **9** (+2 DeploymentTests), unit **30**, integration **114 (111 pass + 3 Docker skips)** → **150 pass / 3 skip / 0 fail**.

**Quality Gate (PHASE-12):** PASSED for code + artifacts (provider switch, SQL Server migration set + T-SQL ledger trigger, controlled fail-closed migrate step, TLS/secrets/admin-isolation config, CI/CD scan+SBOM+gated deploy, ops scripts, RC gate green). **Infra-gated** (documented, needs real host/DB/daemon): image build+push, scan+SBOM run, SQL Server migrate-from-empty + trigger validation, WebDeploy, TLS at edge, backup/restore/rollback drills, pilot.

**Next:** run the infra-gated steps on the real host; PHASE-13 only on explicit instruction.

---

## Session 011 — 2026-07-16 — PHASE-11 Initial Consumer Applications (prototypes)

**Goal:** Execute PHASE-11 fully — a generated SDK + three thin, bilingual client prototypes proving the RC API is consumable, with no business logic in the clients.

**Environment / tooling**
- `git status` → clean; branch `master`; HEAD `d92946e`. Code state and memory files agreed (PHASE-10 done).
- `dotnet build -warnaserror` (baseline) → **0 warnings, 0 errors**.
- `dotnet tool install --global Microsoft.OpenApi.Kiota` → **Kiota 1.34.1** installed.
- OpenAPI doc obtained by running the API transiently (`ASPNETCORE_ENVIRONMENT=Production dotnet run … --urls http://localhost:5080`) and `curl /openapi/v1.json` → **HTTP 200, 161 KB, openapi 3.1.1, 135 paths**; pinned to `clients/openapi/v1.json`.
- `dotnet workload list` → android/ios/maccatalyst/maui-windows registered by VS; but the CLI SDK band reported **android not installed** (NETSDK1147) → only the MAUI Windows head buildable here.

**Produced**
- `clients/WarehousePlatform.Sdk` — Kiota `generate -l CSharp` from the pin (full client, 288 files) + hand-written `Client/` glue (auth provider, Problem Details handler, view-model DTOs, bilingual `UiStrings`). Pinned `Microsoft.Kiota.Bundle` **1.22.2** to clear NU1903 (GHSA-7j59-v9qr-6fq9) in the 1.20.0 abstractions.
- `clients/WarehousePlatform.BlazorApp` (BFF, SSR), `clients/WarehousePlatform.Wpf` (MVVM/DPAPI), `clients/WarehousePlatform.Maui` (SecureStorage + bounded offline queue). `clients/` `Directory.Build.props`/`Directory.Packages.props`/`WarehousePlatform.Clients.slnx` isolate them from the RC gate.
- `ClientBoundaryTests` (ArchitectureTests) + `clients/WarehousePlatform.Sdk.Tests`.
- `docs/decisions/ADR-0014-client-sdk-and-prototypes.md`, `docs/CLIENTS.md`, CHANGELOG, BACKLOG B-31, memory files.

**Build/test (exact commands + results)**
- SDK: `dotnet build clients/WarehousePlatform.Sdk/…` → **0 warnings, 0 errors**.
- Blazor: `dotnet build …BlazorApp` → **0/0**; boot test `dotnet run … --urls http://localhost:5188` → server up; `/lang/ar` → **302** (localization ok); `/` → **500** = OIDC discovery against the placeholder authority `idp.example` (No such host) — i.e. the BFF auth challenge fires correctly (runtime-gated: no real IdP).
- WPF: `dotnet build …Wpf` (net10.0-windows) → **0 errors**.
- MAUI: `dotnet build …Maui -p:MauiTargets=net10.0-windows10.0.19041.0` → **0 errors** (Windows head).
- Root RC gate: `dotnet build -warnaserror` → **0 warnings, 0 errors**.
- Server suite: unit **30 pass**; architecture **7 pass** (+ClientBoundaryTests); integration **114 (111 pass + 3 Docker skips)** → **148 pass / 3 skip / 0 fail**.
- Client smoke: `dotnet run --project clients/WarehousePlatform.Sdk.Tests` → **6 pass / 0 fail**.

**Quality Gate (PHASE-11):** PASSED for everything verifiable headless (SDK-only consumption, PKCE/BFF auth wiring, per-platform token storage, idempotent write, bilingual RTL/LTR, Problem Details verbatim, no Domain/Infra refs, no Linux claim, RC gate green). Live OIDC login + live E2E vs a running RC API and Android/iOS/MacCatalyst device builds are **runtime/device-gated** (documented; need real infra/toolchains).

**Next:** Runtime/device validation of the prototypes on real infra, then PHASE-12 (only on explicit instruction).

---

## Session 010 — 2026-07-16 — PHASE-09 + PHASE-10 (batch)

**Goal:** Complete PHASE-09 (Replenishment, Reporting & Integrations) and PHASE-10 (API Hardening & Release Candidate) in one session.

**Produced — PHASE-09**
- `Replenishment.Domain` (`ReorderRule`) + `Integrations.Domain` (`OutboxMessage`, `WebhookSubscription`, `WebhookDelivery`) — new modules + wiring.
- BuildingBlocks: `WebhookSigner` (HMAC-SHA256 + replay window, constant-time verify) + `OutboundUrlGuard` (SSRF).
- Persistence: `ReplenishmentService` (recommendation-only reorder + transfer suggestions), `ReportingService` (stock-card/movements/receipts/issues/below-min/dashboard, read-only, reconciling with the ledger), `IntegrationsService` (webhook subs SSRF-guarded + outbox enqueue + at-least-once signed dispatch) + configs + DbSets + migration `ReplenishmentIntegrations` (4 tables).
- Api: `ReplenishmentReportingEndpoints` + `IntegrationsEndpoints` + DI. 6 permissions. ADR-0013.
- Tests: `WebhookSecurityTests` (unit: HMAC + SSRF matrix), `ReplenishmentReportingIntegrationsTests` (suggestions at/below ROP, transfer, stock-card reconcile, below-min, outbox signed delivery + idempotent, SSRF reject, isolation).

**Produced — PHASE-10**
- `ReleaseCandidateHardeningTests` (SQLite): after a cross-phase batch the projection reconciles with the ledger (zero drift) + every balance holds its invariant; rebuild reproduces the projection.
- RC docs: `SECURITY_REVIEW_RESULTS.md` (OWASP API Top 10), `PERF_BASELINE.md`, `RUNBOOK.md`, `RELEASE_NOTES_RC.md`, `API_REFERENCE.md`.
- Index/API-consistency review (no changes needed; no speculative indexes added).

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors** (fixed CA1305 on decimal.ToString in the CSV export via InvariantCulture).
- `dotnet ef migrations add ReplenishmentIntegrations_20260716` → succeeded; verified 4 tables (reorder_rules, outbox_messages, webhook_subscriptions, webhook_deliveries).
- Ran all 3 test projects via MTP → **147 passed, 3 skipped (Docker), 0 failed** (unit 30, arch 6, integration 114 = 111 pass + 3 skip).

**Decisions / notes**
- Suggestions & reports computed on demand (no suggestion/read-model tables); outbox HTTP-send + hosted workers runtime-gated (ADR-0013).
- PHASE-10 is fundamentally a hardening/review/docs pass; load/failure/backup-restore/live-migration-timing require Docker/staging and run in CI — documented, not run locally.
- RC ready to tag (`v1.0.0-rc.1`) — a maintainer release action, not automated here.

**Quality Gates (PHASE-09 + PHASE-10):** PASSED — suggestions recommendation-only; reports reconcile with the ledger; outbox at-least-once + signed webhooks + SSRF; ledger invariants hold (reconcile drift = 0; rebuild reproduces projection); OWASP API Top 10 reviewed (no unresolved high/critical); no breaking API changes; build clean; suite green.

**Next:** PHASE-11 Initial Consumer Applications — thin client prototypes (only on explicit instruction).

---

## Session 009 — 2026-07-16 — PHASE-08 Returns, Quality & Traceability

**Goal:** Build returns (customer/internal/supplier) + disposition, quality inspection with sampling/acceptance, quarantine/rework, and traceability (backward/forward/recall/expiry), all through the movement engine.

**Produced**
- `Returns.Domain` + `Quality.Domain` (new modules + slnx/csproj wiring): `ReturnOrder`(+lines), `Rma`, `QualityOrder`, `SamplingPlan`, `ReworkOrder`, enums.
- Persistence: `ReturnsService` (receive = Receipt + Quarantine; disposition restock/scrap/RTS/rework/quarantine; append-only reverse preserving trace) + `QualityService` (sample/inspect/accept-gated-by-acceptance/reject; quarantine release; rework complete; backward/forward trace + recall simulation + expiry over the ledger) + configs + DbSets + migration `ReturnsQuality` (6 tables).
- Api: `ReturnsEndpoints` + `QualityEndpoints` (`/api/v1/returns/*`, `/api/v1/quality/*`) + DI. 10 permissions.
- Tests: `ReturnsQualityServiceTests` (11) + `ReturnsQualityApiTests` (2) + harness helpers (`Returns`, `Quality`, `IssueSerialAsync`, `QuarantineStockAsync`). ADR-0012.

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors** (after removing an unread `currentUser` primary-ctor param on both services — CS9113).
- `dotnet ef migrations add ReturnsQuality_20260716` → succeeded; verified 6 tables (return_orders, return_lines, rmas, quality_orders, sampling_plans, rework_orders).
- Ran all 3 test projects via MTP → **127 passed, 3 skipped (Docker), 0 failed** (unit 19, arch 6, integration 105 = 102 pass + 3 skip).

**Decisions / notes**
- **Traceability computed over the immutable ledger** (DocumentType/DocumentId + lot/serial) — no denormalized trace table; read-model deferred (pending ADR).
- Deviations from the PHASE-08 table list (disposition-on-line, inspection/acceptance folded into quality order/sampling plan, recall read-only inline) — documented in ADR-0012.
- Serial return safety reuses the engine's `SerialUnit.Receive` guard (a never-shipped serial can't be restocked) — no new guard.

**Quality Gate (PHASE-08):** PASSED — returns + dispositions post correct movements; quality sampling/acceptance drives release/quarantine; backward/forward trace + recall correct; expiry enforced; reversal preserves the trace chain; scoping; build clean; suite green.

**Next:** PHASE-09 Replenishment, Reporting & Integrations (only on explicit instruction).

---

## Session 008 — 2026-07-16 — PHASE-07 Outbound, Picking, Packing & Shipping

**Goal:** Build the outbound flow (issue orders, FIFO/FEFO allocation, pick/short/backorder, substitution, pack, dispatch, PoD, reversal), all posting through the movement engine.

**Produced**
- `Outbound.Domain` (new module + slnx/csproj wiring): `IssueOrder`(+lines), `Allocation` (pick unit), `Backorder`, `Package`(+contents), `Dispatch`(+lines, embedded PoD), enums.
- Persistence: `OutboundService` (allocate via removal strategy FIFO/FEFO excluding expired/quarantined/blocked; pick full/partial/short + backorders; substitution; pack/stage; dispatch = ReleaseReservation + Issue, atomic + idempotent; PoD; reverse; backorder release) + `OutboundConfigurations` + DbSets + migration `Outbound` (8 tables).
- Api: `OutboundEndpoints` (`/api/v1/outbound/*`) + DI. 9 permissions.
- Tests: `OutboundServiceTests` (10) + `OutboundApiTests` (2) + harness helpers (`Outbound`, `ReceiveAsync` expiry param, `ReceiveSerialAsync`). ADR-0011.

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors**.
- `dotnet ef migrations add Outbound_20260716` → succeeded; verified 8 tables (issue_orders, issue_order_lines, allocations, backorders, packages, package_contents, dispatches, dispatch_lines).
- Ran all 3 test projects via MTP → **114 passed, 3 skipped (Docker), 0 failed** (unit 19, arch 6, integration 92 = 89 pass + 3 skip).

**Decisions / notes**
- Dispatch uses **ReleaseReservation + Issue** (`DocumentType="Dispatch"`) rather than ConfirmReservation, so reversal is uniform and needs no engine change.
- Deviations from the PHASE-07 table list (allocation-is-the-pick-unit, substitution-on-line, PoD-on-dispatch, shipments/dispatches merged) — documented in ADR-0011. Wave/cluster/zone picking out of scope (backlog PHASE-13).
- Removal strategy computed in-memory over candidate balances (FIFO by receipt occurred_at, FEFO by expiry); fine for current scale.

**Quality Gate (PHASE-07):** PASSED — FIFO/FEFO correct & separate from valuation; expired/quarantined/blocked never shipped; serial completeness + expiry gates; partial/short pick + backorders + gated substitution; dispatch idempotent + reversible; scoping; build clean; suite green.

**Next:** PHASE-08 Returns, Quality & Traceability (only on explicit instruction).

---

## Session 007 — 2026-07-16 — PHASE-06 Internal Operations

**Goal:** Build internal warehouse operations (relocation, transfer, reservation, blocking, scrap, counts, adjustments, replenishment, negative-stock policy), all posting through the movement engine.

**Produced**
- `InternalOperations.Domain` (new module + slnx/csproj wiring): `RelocationTask`, `WarehouseTransfer`(+lines, state machine), `StockAdjustment`(+lines), `ScrapOrder`, `StockCount`(+lines, cycle+physical unified), `ReplenishmentTask`, enums.
- Persistence: `InternalOperationsService` (relocation, transfer ship/receive with transit-loss, adjustment/count posting via signed-delta Adjust/Issue, scrap, status changes, replenishment, reversals — atomic + idempotent through the engine) + `InternalOperationsConfigurations` + DbSets + migration `InternalOperations` (9 tables + 2 warehouse columns).
- `Warehouse` gained `AllowNegativeStock` + `ApprovalThresholdQty`. `PostMovementCommand` gained optional `AllowNegative`; engine threads it through issue/move/adjust and maps the DB non-negative CHECK violation to a clean `inventory.negative_stock_forbidden`.
- Api: `InternalOperationsEndpoints` (`/api/v1/internal/*`) + DI. 20 permissions. SoD → 403 and approval-required → 409 mapping added to `InventoryProblem`.
- Tests: `InternalOperationsServiceTests` (12) + `InternalOpsApiTests` (2) + harness helpers (`InternalOps`, `AddWarehouseAsync`, `AddLocationAsync`, `ReceiveAsync`, `SetWarehousePolicyAsync`). ADR-0010; KI-005.

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors**.
- `dotnet ef migrations add InternalOperations_20260716` → succeeded; verified 9 tables + `allow_negative_stock` / `approval_threshold_qty` on `warehouses`.
- Ran all 3 test projects via MTP → **102 passed, 3 skipped (Docker), 0 failed** (unit 19, arch 6, integration 80 = 77 pass + 3 skip).

**Decisions / notes**
- Discovered the engine's `Adjust` path is increase-only (rejects `Quantity <= 0`); routed decreases through `Issue` (`PostSignedDeltaAsync`). Two initial test failures came from this + a negative-count assertion; both fixed.
- **Maintainer decision** (asked mid-session): keep the PHASE-04 DB non-negative floor; defer negative-balance persistence (KI-005). App-layer policy + permission + endpoint ship; engine returns a clean error at the DB floor.
- Deviations from the PHASE-06 table list (no status_changes/allocations/approvals/replenishment-rules tables; unified counts) — documented in ADR-0010.

**Quality Gate (PHASE-06):** PASSED — engine-only posting, transfer state machine + partial/transit-loss, approvals + SoD, negative-stock default enforced (override deferred), count variance, idempotency + reversal, scoping; build clean; suite green.

**Next:** PHASE-07 Outbound, Picking, Packing & Shipping (only on explicit instruction).

---

## Session 006 — 2026-07-16 — PHASE-05 Inbound & Putaway

**Goal:** Build receiving + putaway, posting entirely through the movement engine.

**Produced**
- Inbound.Domain: ExpectedReceipt(+lines, tolerance), GoodsReceipt(+lines), PutawayTask, enums.
- Persistence: configs + DbSets + `InboundService` (atomic idempotent post via engine in a DB transaction, reverse, putaway suggest/complete) + migration `Inbound_Putaway` (5 tables). Extended `MovementEngine` reversal to Quarantine/Block/Move.
- Api: `InboundEndpoints` (expected-receipts, receipts create/get/post/reverse/labels, putaway list/suggest/complete). 7 inbound permissions + role grants. Tracking-flag lock enforced in the catalog endpoint.
- Tests: `InboundServiceTests` (full/idempotent/quarantine/blind/lot+serial/reverse/putaway/isolation/tolerance-theory) + `InboundApiTests` (over-tolerance override flow, warehouse scope 403). ADR-0009.

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors**.
- `dotnet ef migrations add Inbound_Putaway_20260716` → succeeded; script verified 5 inbound tables.
- Ran all 3 test projects via MTP → **88 passed, 3 skipped (Docker), 0 failed** (unit 19, arch 6, integration 63 + 3 skip).

**Notable fix**
- `ReverseReceiptAsync` ordered ledger transactions by `OrderByDescending(MovementType)`, but the enum is stored as a string → sorted "Receipt" before "Quarantine", reversing the receipt while stock was still quarantined (reversal_insufficient). Fixed with an explicit in-memory order (non-Receipt first).

**Quality Gate:** PASSED — receipts post through the engine, tolerance/blind/lot/serial/quarantine/idempotency/reversal/putaway all tested; warehouse/org scoping enforced.

**Next:** PHASE-06 Internal Operations (only on explicit instruction).

---

## Session 005 — 2026-07-16 — PHASE-04 Inventory Ledger & Stock Balance ⭐

**Goal:** Build the immutable ledger + rebuildable balance projection — the critical phase.

**Produced**
- Inventory.Domain: InventoryTransaction (immutable), StockBalance (buckets + invariant), Lot, SerialUnit, Reservation, IdempotencyRecord, enums.
- Persistence: EF configs (incl. non-negative check constraint, StockKey unique index), ledger immutability in SaveChanges, `MovementEngine` (all movement types + reservations + reversal + idempotency + optimistic concurrency + FEFO), `InventoryReconciliation` (reconcile + rebuild), migration `Inventory_Ledger` with the PostgreSQL append-only trigger.
- Api: `InventoryEndpoints` (movements/reservations/reverse/balances/ledger/lots/serials/reconcile/rebuild), Idempotency-Key header, warehouse scope; string-enum JSON already on. 7 inventory permissions.
- Tests: `InventoryEngineHarness` + the 11 mandatory ledger tests (engine-level, SQLite); `InventoryApiTests` (endpoint scope/permission); `InventoryPostgresTests` (Docker-gated real-parallel reservation + DB-trigger immutability). ADR-0008.

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors**.
- `dotnet ef migrations add Inventory_Ledger_20260716` → succeeded; `migrations script --idempotent` → 6 tables + check constraint + append-only trigger verified.
- Ran all 3 test projects via MTP → **74 passed, 3 skipped (Docker), 0 failed** (unit 19, arch 6, integration 49 + 3 skip).

**Notable fix**
- `MovementEngine.PostMovementAsync` built ledger entries into a local list but never added them to the context — receipts persisted no ledger row. Fixed with `db.InventoryTransactions.AddRange(transactions)`.

**Decisions / deviations (ADR-0008)**
- StockKey excludes status (buckets are the decomposition); concurrency conflict surfaces as 409 (client/gateway retry is the upgrade path); engine lives in Persistence; Adjust is increase-only for now; real-parallel + DB-trigger tests are Docker-gated.

**Special Inventory-Ledger Quality Gate:** PASSED — all 11 mandatory tests green; immutability/concurrency/invariant/rebuild/reconcile proven (DB-level concurrency + trigger validated on CI).

**Next:** PHASE-05 Inbound & Putaway (only on explicit instruction).

---

## Session 004 — 2026-07-16 — PHASE-03 Catalog & Warehouse Topology

**Goal:** Model the master data the inventory ledger depends on.

**Produced**
- Modules Catalog.Domain (Item + ItemBarcode/ItemUomConversion/ItemPackagingLevel, Category, UnitOfMeasure, ReasonCode, enums) and Warehouses.Domain (Warehouse, Zone, Location, Dock, enums).
- 9 new permissions + default-role grants; CSV helper (`Csv`, injection-safe) in BuildingBlocks.Application.
- Persistence configs for 11 tables + migration `Catalog_WarehouseTopology`; global `ValueGeneratedNever` for Guid keys.
- ~30 endpoints across CatalogEndpoints, WarehouseTopologyEndpoints (warehouse-scoped writes), ImportExportEndpoints. String-enum JSON converter.
- Tests: CSV unit tests + CatalogTopologyTests (uniqueness, UOM validation, tracking-flag, category cycle, import/export, isolation, authz).
- ADR-0007 (star UOM model, optional topology depth, tracking-flag lifecycle).

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors**.
- `dotnet ef migrations add Catalog_WarehouseTopology_20260716` → succeeded; `migrations script --idempotent` → 11 snake_case tables verified.
- Ran all 3 test projects via MTP → **60 passed, 1 skipped (Docker), 0 failed** (unit 19, arch 6, integration 35 + 1 skip).

**Notable fix**
- Guid-key child entities (ItemBarcode) added via a navigation were misclassified as Modified → concurrency 500. Root-caused to EF assuming Guid keys are store-generated; fixed by setting `ValueGeneratedNever` on all Guid `Id` keys. Also made `GET /items` page/pageSize optional.

**Quality Gate:** PASSED except the Docker-gated live-migration test (skipped locally; runs on CI).

**Next:** PHASE-04 Inventory Ledger & Stock Balance (the critical phase; only on explicit instruction).

---

## Session 003 — 2026-07-16 — PHASE-02 Identity, Organizations & Security

**Goal:** Turn the skeleton into a secured, multi-tenant platform.

**Produced**
- New projects: `BuildingBlocks.Application`, `BuildingBlocks.Web`, `Modules.IdentityAccess.Domain`, `Modules.Organizations.Domain`, `Modules.Audit.Domain`, `WarehousePlatform.Persistence`.
- Retired the PHASE-01 throwaway `PlatformDbContext`/`platform_meta`; introduced `WarehouseDbContext` (tenant global filter, snake_case, concurrency token, in-transaction immutable audit).
- JWT resource-server auth, permission-based authz (dynamic `perm:` policy provider), warehouse scope, security headers, per-principal rate limiting, Problem Details + correlation id, ADR-0006.
- 11 endpoints; EF migration `Security_IdentityOrganizationsAudit` (9 tables).
- Test suite: authn hardening, authz 403, warehouse scope, tenant isolation, mass assignment, audit written+immutable, rate limit, conventions (SQLite in-memory + minted test JWTs).

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors**.
- `dotnet ef migrations add Security_IdentityOrganizationsAudit_20260716` → succeeded; `migrations script --idempotent` → 9 snake_case tables verified.
- Ran all 3 test projects via MTP → **41 passed, 1 skipped (Docker), 0 failed** (unit 11, arch 6, integration 24 + 1 skip).

**Decisions / deviations**
- ADR-0006: shared-DB tenant filter, single DbContext composition, flat permissions, immutable audit.
- Pinned `Microsoft.OpenApi` 2.11.0 and `SQLitePCLRaw.lib.e_sqlite3` 2.1.12 to clear NU1903.
- Disabled CA1711/CA1848 (with CA1716); SQLite-only DateTimeOffset ordering converter (test provider).
- Deferred: direct user permission grants, service-client secret rotation, user PATCH, org GET/PATCH.

**Quality Gate:** PASSED except the Docker-gated live-migration test (skipped locally; runs on CI).

**Next:** PHASE-03 Catalog & Warehouse Topology (only on explicit instruction).

---

## Session 002 — 2026-07-16 — PHASE-01 Solution Bootstrap

**Goal:** Build the compiling, runnable, tested skeleton.

**Environment**
- `dotnet --list-sdks` → 10.0.301 (used). `docker info` → **NOT available** (blocks Testcontainers + Aspire run).
- Updated global `dotnet-ef` 10.0.2 → 10.0.10; installed `xunit.v3.templates`.

**Produced**
- Solution `WarehousePlatform.slnx` + 10 projects (see CURRENT_PHASE.md).
- API endpoints `/api/v1/ping`, `/health/live`, `/health/ready`, `/openapi/v1.json`; ProblemDetails; correlation-id middleware.
- BuildingBlocks.Domain base types; Infrastructure PlatformDbContext + baseline migration `platform_meta`; ServiceDefaults OpenTelemetry.
- Tests: 11 unit, 3 architecture (reflection), 4 integration + 1 Docker-gated skip.
- `.github/workflows/ci.yml`; Central Package Management finalized.

**Commands run + results**
- `dotnet build -warnaserror` → **succeeded, 0 warnings, 0 errors**.
- `dotnet ef migrations add Platform_InitialBaseline_20260716` → succeeded.
- `dotnet ef migrations script --idempotent` → verified `platform_meta` DDL (snake_case, timestamptz) + history table.
- Ran each test project via MTP executable / `dotnet run --project` → **18 passed, 1 skipped, 0 failed**.

**Decisions / deviations**
- Architecture tests via **reflection** (ArchUnitNET id not on NuGet).
- Pinned `Microsoft.OpenApi` 2.11.0 to clear NU1903 (vulnerable transitive 2.0.0).
- Dropped xmin concurrency from baseline table (real concurrency tokens land in PHASE-04).
- **Aspire AppHost deferred** (Docker-only; dev-orchestration, not a runtime dep).
- Disabled CA1716 (no VB); relaxed CA1707/CA1859/xUnit1051 for tests; marked Migrations as generated code.

**Quality Gate:** PASSED except two Docker-gated items (live migration-apply test skipped locally; Aspire AppHost deferred). Documented in KNOWN_ISSUES.

**Next:** PHASE-02 Identity, Organizations & Security (only on explicit instruction).

---

## Session 001 — 2026-07-16 — PHASE-00 Discovery, Research & Project Brain

**Goal:** Create the project brain and full planning set. No business functionality.

**Environment inspected**
- `git status` → clean working tree; only `.gitattributes`, `.gitignore` tracked. Branch `master`.
- `dotnet --info` / `--list-sdks` → SDK **10.0.301** and 8.0.408 installed; MAUI workloads (android, ios, maccatalyst, maui-windows) present.

**Decisions**
- Pin the stack to the **installed** .NET 10.0.301 toolchain (per user instruction "استخدم الموجود المثبت هنا"). No upgrade.
- Accepted ADR-0001…0005.

**Produced**
- Root: AGENTS.md, README.md, CHANGELOG.md, Directory.Build.props, Directory.Packages.props, .editorconfig.
- `.agent/`: BRAIN.md, STATE.yaml, CURRENT_PHASE.md, NEXT_ACTIONS.md, SESSION_LOG.md, HANDOFF.md.
- `docs/`: charter, product vision, requirements, scope matrix, domain glossary (AR/EN), domain model, architecture, data architecture, API guidelines, security model, permissions matrix, observability, test strategy, devops & deployment, quality gates, traceability matrix, risks, assumptions, known issues, dependencies, backlog.
- `docs/research/`: tech-stack verification, competitor analysis, WMS requirements research.
- `docs/decisions/`: ADR-0001…0005.
- `docs/phases/`: PHASE-00…PHASE-13.
- `docs/prompts/`: session-start (AR), session-end checklist (AR), phase-execution, code-review, security-review, bug-fix.

**Build/test:** N/A — no code exists. `dotnet build` / `dotnet test` not applicable this session.

**Quality Gate (PHASE-00, planning-only):** PASSED — brain complete, consistent, stack-pinned.

**Next:** PHASE-01 Solution Bootstrap (only on explicit instruction).
