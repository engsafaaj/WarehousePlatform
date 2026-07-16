# PHASE-11 — Initial Consumer Applications (PROTOTYPES ONLY)

> These are **integration-proof prototypes**, not final products. They prove that a real client can authenticate, consume the OpenAPI-generated SDK, and perform basic warehouse operations against the RC API — nothing more. No business logic lives in the clients.

## 1. Phase name
Initial Consumer Applications (Prototypes).

## 2. Goal
Build three thin client prototypes — WPF (Windows), MAUI (Android/iOS/Windows/MacCatalyst), Blazor Web App (BFF) — each consuming the OpenAPI-generated client, authenticating properly, and performing a small set of read + one write operation, with bilingual (Arabic RTL / English LTR) UI, unified Problem Details error handling, and correct token storage. They validate the API end to end from real clients.

## 3. Why it comes in this order
Clients need a stable, hardened API (PHASE-10 RC) and a complete, published OpenAPI contract. Building them earlier would chase a moving contract. As prototypes they also surface API usability issues before the full client platforms (PHASE-13) are scoped.

## 4. Prerequisites
PHASE-10 RC: stable OpenAPI 3.1 contract, auth (OIDC) working, Problem Details consistent. OIDC client registrations for each app type (Auth Code + PKCE for MAUI/Blazor; appropriate flow for WPF).

## 5. In-scope
- **OpenAPI-generated client SDK** consumed by all three apps (single source of truth for API access).
- **WPF prototype**: MVVM, DI, HttpClientFactory or generated SDK, secure Windows token storage (DPAPI/credential locker), Arabic RTL + English LTR, light/dark theme, dashboard, item search, stock-by-warehouse/location view, barcode-as-keyboard input, one simple operation (receive OR internal transfer), Problem Details handling, session-expiry handling, connection-status indicator. **No business logic in client.**
- **MAUI prototype**: targets Android/iOS/Windows/MacCatalyst per support (NO Linux), Auth Code + PKCE, SecureStorage for tokens, barcode/QR scan abstraction, item search, stock view, one basic operation, connectivity detection, safe retry, **bounded pending-operation queue**, no double-submit after reconnect, worker-friendly UI. **No business logic in client.**
- **Blazor Web App prototype**: BFF / server-side token handling (tokens never in browser JS), login, dashboard, items, warehouses, stock inquiry, one simple operation screen, responsive, Arabic RTL + English LTR, authorization-aware navigation, unified error handling. **No business logic in client.**
- Smoke + E2E tests for each app against a running API.

## 6. Out-of-scope
- Full operational client systems (PHASE-13): advanced offline sync, label designer, RFID, voice picking, wave/cluster picking, etc.
- Any business rule/validation duplicated in the client (server is authoritative).
- Direct DB access from clients; referencing Domain/Infrastructure projects.
- **Official Linux support for MAUI** (not claimed).
- App store publishing, MDM, code-signing pipelines (backlog/deployment).

## 7. Affected modules
No server modules change. New client projects consume the API. May prompt minor API/OpenAPI refinements (non-breaking) discovered during integration.

## 8. Expected files/projects
```
clients/
  WarehousePlatform.Sdk/                 (generated from OpenAPI; shared by all clients)
  WarehousePlatform.Wpf/                 (MVVM, DI)
  WarehousePlatform.Maui/                (Android/iOS/Windows/MacCatalyst)
  WarehousePlatform.BlazorApp/           (Blazor Web App, BFF server-side)
tests/
  WarehousePlatform.Wpf.UiTests/         (smoke)
  WarehousePlatform.Maui.UiTests/        (smoke)
  WarehousePlatform.Blazor.E2ETests/     (Playwright smoke/E2E)
```

## 9. Domain rules
None in the clients — clients hold no domain rules. They must: send Idempotency-Keys on the write operation (from the SDK), honor ETag/If-Match where the SDK exposes it, display server validation (Problem Details) verbatim, and never invent stock logic. Server remains the single source of truth.

## 10. Expected API endpoints
Consumed (not defined) via the SDK: `/api/v1/me`, `/items` (search), `/inventory/balances` (stock by warehouse/location), `/warehouses`, and one write path — `/inbound/receipts` (+ post) OR `/internal/relocations`/`/internal/transfers`, plus `/dashboard/summary`. No new endpoints.

## 11. Database changes
None. Clients never touch the database. (Local device storage only: encrypted token store; MAUI bounded pending-operation queue in local secure/app storage.)

## 12. Security requirements
- **Token storage rules**: WPF → DPAPI/Windows credential locker; MAUI → SecureStorage; Blazor → server-side/BFF, tokens never exposed to browser JS. No tokens in logs, URLs, or local plaintext.
- Auth Code + PKCE for MAUI and Blazor; appropriate secure flow for WPF; refresh handled securely; session expiry → re-auth.
- Clients enforce authorization-aware navigation (hide/disable unavailable actions) but rely on the server for real enforcement.
- No secrets embedded in client binaries; OIDC public clients use PKCE (no client secret on device).
- Bounded pending-operation queue prevents unbounded local data growth and double-submit after reconnect (idempotency keys reused per queued op).

## 13. Logging & observability
Client-side structured logging (no tokens/PII); correlation id propagated from client to API (send `X-Correlation-Id`) so a client action can be traced server-side. Connection-status and error events logged locally. Optional OTel client instrumentation to the same backend.

## 14. Test cases
- **Auth**: login via OIDC succeeds; expired session triggers re-auth; tokens stored in the correct secure store per platform (verify not in plaintext).
- **Read**: item search returns results; stock-by-warehouse/location view matches API; dashboard loads.
- **Write**: the one operation (receive/transfer/relocation) posts successfully with an Idempotency-Key; a retry after timeout does not double-submit (server idempotency + client queue).
- **Error handling**: a Problem Details error (e.g., 403/409/422) is displayed clearly; no raw stack traces.
- **Bilingual**: Arabic RTL and English LTR layouts render correctly; switching language flips direction.
- **MAUI offline**: connectivity loss queues the operation (bounded queue); on reconnect it submits once, no duplicates; queue capacity enforced.
- **Barcode**: WPF barcode-as-keyboard input parses; MAUI scan abstraction returns a code (mocked in tests).
- **SDK**: clients compile only against the generated SDK; no reference to Domain/Infrastructure (arch/build check).
- E2E smoke per app against a running RC API.

## 15. Performance considerations
Clients are thin: paginate lists, debounce search, cache reference data briefly, avoid chatty calls. MAUI queue bounded (size + age). Blazor server-side rendering keeps payloads small. Startup and first-meaningful-view times noted but not optimized heavily (prototypes).

## 16. Migration considerations
None (no DB). SDK regeneration is the "migration" concern: pin the OpenAPI version the SDK was generated from; regenerate on contract change; a breaking API change means a new API version, not a silent SDK break.

## 17. Documentation updates
`docs/CLIENTS.md`: how to run each prototype, OIDC setup, token storage per platform, supported MAUI targets (explicitly no Linux), and the "prototype not product" disclaimer. ADR: SDK generation approach, BFF for Blazor, token storage per client. `CHANGELOG.md`, brain files.

## 18. Risks
- **Business logic creeping into clients**. Mitigation: arch/build check (no Domain/Infrastructure refs) + review; server authoritative.
- **Insecure token storage**. Mitigation: platform secure stores enforced + tests verifying no plaintext.
- **Double-submit after reconnect (MAUI)**. Mitigation: idempotency keys + bounded queue + single-flush test.
- **Claiming Linux support**. Mitigation: docs explicitly exclude Linux for MAUI.
- **SDK drift from contract**. Mitigation: pin + regenerate + CI check.

## 19. Step-by-step implementation plan
1. Generate the OpenAPI client SDK; wire CI to regenerate on contract change.
2. WPF: MVVM shell, DI, SDK, secure token store, login, dashboard, item search, stock view, barcode-as-keyboard, one write op, Problem Details + session-expiry + connection status, AR/EN + light/dark.
3. MAUI: Auth Code+PKCE, SecureStorage, scan abstraction, item search, stock view, one op, connectivity detection + bounded queue + safe retry + no double-submit, worker UI.
4. Blazor: BFF server-side auth, login, dashboard, items, warehouses, stock inquiry, one op screen, responsive, AR/EN, authz-aware nav, unified errors.
5. Smoke/E2E tests per app against RC API; arch check (no Domain/Infra refs).
6. Docs/ADR/CHANGELOG/brain.

## 20. Measurable outputs
- Three prototypes that log in, read (items/stock/dashboard), and perform one write against the RC API.
- Tokens stored in the correct secure store per platform (verified).
- MAUI offline queue flushes once with no duplicates.
- Bilingual RTL/LTR working; Problem Details surfaced cleanly.
- Clients build only against the generated SDK; smoke/E2E green.

## 21. Quality Gate
- [ ] All three prototypes authenticate (correct flow) and consume only the generated SDK.
- [ ] Token storage rules honored per platform; no tokens in plaintext/logs.
- [ ] One write op works with idempotency; MAUI no double-submit after reconnect.
- [ ] Bilingual RTL/LTR + Problem Details handling working.
- [ ] No client references Domain/Infrastructure; no client-side business logic; no DB access.
- [ ] Smoke/E2E green; MAUI does not claim Linux support.

## 22. Definition of Done
Three thin, bilingual prototype clients (WPF, MAUI, Blazor BFF) authenticate securely, consume the generated SDK, perform basic reads and one write with correct idempotency and error handling, store tokens per platform rules, and pass smoke/E2E tests — proving the API is consumable by real clients. They are explicitly prototypes, not final systems.

## 23. Rollback/recovery considerations
Clients are stateless against the server (server holds truth); uninstalling/reinstalling loses only local token/queue. Rollback = revert client projects; no server/data impact. SDK regeneration reversible via pinned OpenAPI version.

## 24. Final checklist
- [ ] Generated SDK shared by all clients.
- [ ] WPF prototype complete per scope (secure token store, AR/EN, one op, error/session/connection handling).
- [ ] MAUI prototype complete (PKCE, SecureStorage, scan, bounded offline queue, no double-submit, no Linux claim).
- [ ] Blazor prototype complete (BFF, AR/EN, authz-aware nav, unified errors).
- [ ] No business logic / Domain-Infra refs / DB access in clients; smoke/E2E green.
- [ ] Docs/ADR/CHANGELOG/brain updated.
