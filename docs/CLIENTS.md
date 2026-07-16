# CLIENTS.md — Consumer application prototypes (PHASE-11)

> **Prototypes, not products.** These three clients are *integration-proof prototypes*: they prove the
> hardened RC API is consumable by real clients (auth + generated SDK + a few round-trips + one write).
> They hold **no inventory business logic** — the API is the single source of truth (AGENTS.md §1).
> Full operational client systems are PHASE-13. Decisions: [ADR-0014](decisions/ADR-0014-client-sdk-and-prototypes.md).

## Live pilot deployment (how to test the clients)

The API is deployed and live at **http://warehousepro.runasp.net** (SQL Server, ADR-0015/0016), seeded with
sample data (DEMO org, MAIN/WEST warehouses, 10+ items, stock). The clients are configured to point at it
by default and log in with **username/password** against the pilot login endpoint (`/api/v1/auth/token`,
ADR-0016) — no external IdP needed for the pilot.

**Pilot credentials:** username `admin`, password `WarehousePilot#2026` (stored host-only in the gitignored
`deploy/pilot-secrets.env`; rotate for real use).

| Client | Run it | Notes |
|--------|--------|-------|
| **Blazor** | `dotnet run --project clients/WarehousePlatform.BlazorApp` → open the shown localhost URL | Login page → enter the pilot credentials → dashboard/items/stock/warehouses show live data; Receive posts a movement. Fully runnable in a browser. |
| **WPF** (Windows) | `dotnet run --project clients/WarehousePlatform.Wpf` | Enter username/password in the top bar → Sign in → Load Dashboard/Items/Stock; Receive posts a movement. |
| **MAUI** | `dotnet build clients/WarehousePlatform.Maui -p:MauiTargets=net10.0-windows10.0.19041.0` then run the Windows head (or Android/iOS on their toolchains) | Login fields → Sign in → reads + Receive with the bounded offline queue. |

All three consume only the generated SDK; the API enforces every rule. Base URL is configurable (Blazor
`appsettings.json` `Api:BaseUrl`; WPF `WpfConfig`; MAUI `MauiConfig`).

## Layout

```
clients/
  openapi/v1.json                 # pinned OpenAPI 3.1.1 contract (SDK source of truth)
  regen-sdk.ps1                   # regenerate the SDK from the pin (Kiota)
  Directory.Build.props           # client-only build settings (isolated from the server RC gate)
  Directory.Packages.props        # client-only package versions
  WarehousePlatform.Clients.slnx  # client solution (separate from the root RC solution)
  WarehousePlatform.Sdk/          # generated Kiota client + hand-written glue (Client/)
  WarehousePlatform.Sdk.Tests/    # SDK glue smoke tests (no live API needed)
  WarehousePlatform.BlazorApp/    # Blazor Web App, BFF (server-side tokens)
  WarehousePlatform.Wpf/          # WPF, MVVM, DPAPI token storage
  WarehousePlatform.Maui/         # MAUI (Android/iOS/Windows/MacCatalyst — NO Linux)
```

The clients are **not** part of the root `WarehousePlatform.slnx`. The server RC gate
(`dotnet build -warnaserror` on the root solution) is unaffected by client-prototype churn.

## The SDK (single source of API access)

Generated with **Kiota** (chosen over NSwag for OpenAPI 3.1 fidelity — ADR-0014) from the pinned
`clients/openapi/v1.json`. All three apps consume it; none call the API by hand. The generated
`Generated/` tree is never edited. The hand-written `Client/` glue adds what Kiota does not generate:

- `WarehouseApiClientFactory` — bearer auth (scoped to the API host) + Problem Details handler.
- `DelegatingAccessTokenProvider` — pulls the token from a per-platform callback; stores nothing.
- `ProblemDetailsHandler` / `ProblemDetail` / `WarehouseApiException` — surface RFC 9457 **verbatim**.
- `ApiReads` (view-model DTOs for `/me` and `/dashboard/summary`) + `UiStrings` (bilingual AR/EN).

**Regenerate on contract change:** refresh the pin, then run `clients/regen-sdk.ps1`. A compile break
in the clients IS the drift signal. A breaking API change is a new API version, never a silent SDK break.

```powershell
# refresh the pin from a running API, then regenerate
Invoke-WebRequest http://localhost:5080/openapi/v1.json -OutFile clients/openapi/v1.json
pwsh clients/regen-sdk.ps1     # requires: dotnet tool install --global Microsoft.OpenApi.Kiota
```

## Token storage (per platform — never plaintext, never browser JS; AGENTS.md §8)

| Client | Flow | Token storage |
|--------|------|---------------|
| Blazor | OIDC Auth Code + PKCE, **server-side BFF** | Encrypted auth cookie / server session; browser never sees the token |
| WPF    | OIDC Auth Code + PKCE (system browser + loopback) | **Windows DPAPI** (`ProtectedData`, per-user) under `%LOCALAPPDATA%` |
| MAUI   | OIDC Auth Code + PKCE (public client, no secret) | Platform **SecureStorage** (Keychain / Keystore) |

## Running each prototype

All need a reachable RC API (`Api:BaseUrl`) and an OIDC registration (`Oidc:*` / config). The defaults
are placeholders so each app builds and starts offline.

- **Blazor**: `dotnet run --project clients/WarehousePlatform.BlazorApp` → set `Oidc:Authority`,
  `Oidc:ClientId`, `Oidc:ClientSecret` (confidential BFF), `Api:BaseUrl` in `appsettings.json`.
- **WPF** (Windows): `dotnet run --project clients/WarehousePlatform.Wpf` → edit `WpfConfig`.
- **MAUI**: build a single head, e.g. Windows: `dotnet build clients/WarehousePlatform.Maui -p:MauiTargets=net10.0-windows10.0.19041.0`. Android/iOS/MacCatalyst need their SDKs/emulators/signing.

### MAUI supported targets
Android, iOS, Windows, MacCatalyst — **Linux is explicitly not supported/claimed** (PHASE-11 §6).

## What is verified vs runtime/device-gated

Consistent with how PHASES 04/09/10 gate Docker/CI-only work.

**Verified in the dev environment (this session):**
- SDK generates from the pinned contract and compiles clean.
- Blazor app builds and **boots**; unauthenticated `/` correctly drives the OIDC challenge (BFF).
- WPF builds (net10.0-windows); MAUI **Windows head** builds.
- `ClientBoundaryTests` (no client references Domain/Persistence/Infrastructure) — green.
- `WarehousePlatform.Sdk.Tests` (Problem Details parsing, bilingual/RTL, untyped-numeric display) — green.
- Root RC gate stays `-warnaserror` clean; full server suite green.

**Runtime/device-gated (needs infra a headless box lacks):**
- A live OIDC login and live E2E round-trips against a running RC API.
- Building/running the Android/iOS/MacCatalyst MAUI heads (SDKs, emulators/devices, code signing).
- Observing the GUIs; the MAUI offline-queue single-flush on a real device.

## API findings surfaced by the clients (non-breaking; for a future server refinement)

Integrating real clients surfaced two OpenAPI-quality gaps (recorded, not fixed here — changing server
response shapes touches many endpoints and is out of client scope; see BACKLOG):

1. **Undeclared response schemas.** `GET /api/v1/me` and `GET /api/v1/dashboard/summary` return
   anonymous shapes with no declared OpenAPI response type, so Kiota types them as `Stream`. The clients
   deserialize into local view-models (`ApiReads.MeInfo`, `DashboardInfo`). Declaring `Produces<T>` would
   make them typed.
2. **Untyped decimal numerics.** Decimal quantity fields (e.g. on `BalanceSnapshot`) map to Kiota
   `UntypedNode` because of their OpenAPI number format. The clients render them via `ApiReads.Show`.
   A declared `format` (or a typed decimal schema) would restore strong typing.
