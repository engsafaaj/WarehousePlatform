# Next Actions

Immediate, ordered next steps. This is **PHASE-11** — do not start without an explicit instruction.

## Carry-over (small / deferred)
- **client-sdk-generator ADR** (Kiota vs NSwag) — needed before PHASE-11 clients.
- **KI-005**: negative-stock override persistence — decide whether to relax the `ck_stock_balances_non_negative` DB floor (own ADR).
- **Runtime-gated (Docker/staging, CI)**: load & failure tests, backup/restore drill, live migration-apply timing, real-parallel reservation, DB-trigger immutability, distributed rate limiter, resilient integration HTTP client, hosted background workers (outbox dispatch loop, webhook HTTP delivery, export/import job runners).
- Deferred features: trace/report materialized read-models (build if scale demands), generalized import framework, ASN, item/warehouse/org PATCH, wave/cluster/zone picking (PHASE-13).

## PHASE-11 — Initial Consumer Applications (PROTOTYPES ONLY)
1. Adopt the **client-sdk-generator** (Kiota or NSwag) — write the ADR — and generate the SDK from `/openapi/v1.json`.
2. Prove a **thin** client (one of WPF / MAUI / Blazor) can: authenticate via the external OIDC flow (Auth Code + PKCE), consume the generated SDK, and perform **basic** warehouse operations (e.g. list items, post a movement, view balances) against the RC API.
3. **No business logic in clients** — they are integration-proof prototypes only; token storage per platform (Blazor BFF/cookie, WPF secure Windows storage, MAUI SecureStorage).
4. Keep it minimal: prove auth + SDK + a couple of round-trips; not a product.

## Reminders
- One phase per session. The API is the single source of truth — clients never implement inventory rules.
- OpenAPI 3.1 is published at `/openapi/v1.json`; it is the SDK source (see `docs/API_REFERENCE.md`).
- The platform is an RC: build `-warnaserror` clean, 147 tests green (3 Docker-gated skips). Don't regress it.
- Run tests with `dotnet run --project <test-project>`. Update all memory files + CHANGELOG at session end.
