# Tech Stack Verification — WarehousePlatform

> **Verified 2026-07-16 against official sources; project pins to the versions INSTALLED on the build machine (.NET SDK 10.0.301).**
>
> The project name is kept in a central place (not hardcoded); this document verifies the *stack*, not naming. Where the machine-installed version trails the latest published version (e.g. SDK 10.0.301 vs 10.0.302), **we deliberately pin to installed** — no upgrades are recommended here. This file is the single source of truth cited by `SCOPE_MATRIX`, the phase plans, and `Directory.Packages.props`.

## Scope of verification

This covers the runtime/SDK, web framework, data access + providers, dev orchestration, observability, authn/authz posture, databases, client frameworks, and the test/tooling chain. Each row states the version we pin, whether it was verified on 2026-07-16, and the authoritative source consulted.

## Verified version table

| Package / Tool | Version (pinned) | Verified | Source |
|---|---|---|---|
| .NET SDK (build machine) | **10.0.301** (installed) | 2026-07-16 | builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json |
| .NET runtime / SDK (latest available) | runtime 10.0.10 / SDK 10.0.302 | 2026-07-16 | builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json |
| .NET support track | **LTS**, support ends **2028-11-14** | 2026-07-16 | dotnet.microsoft.com/platform/support/policy/dotnet-core |
| Target framework moniker | `net10.0` | 2026-07-16 | learn.microsoft.com/dotnet/standard/frameworks |
| C# language version | **C# 14** (default for `net10.0`) | 2026-07-16 | learn.microsoft.com/dotnet/csharp/whats-new/csharp-14 |
| ASP.NET Core | 10 (in-box) | 2026-07-16 | learn.microsoft.com/aspnet/core |
| Microsoft.AspNetCore.OpenApi | 10.0.x (in-box, **OpenAPI 3.1**) | 2026-07-16 | learn.microsoft.com/aspnet/core/fundamentals/openapi |
| `WithOpenApi()` status | **Deprecated — ASPDEPR002** | 2026-07-16 | learn.microsoft.com/dotnet/fundamentals/syslib-diagnostics/aspdepr002 |
| Swashbuckle.AspNetCore | community-only v10 (not MS-shipped) | 2026-07-16 | github.com/domaindrivendev/Swashbuckle.AspNetCore |
| Microsoft.EntityFrameworkCore | **10.0.10** (2026-07-14) | 2026-07-16 | nuget.org/packages/Microsoft.EntityFrameworkCore |
| Npgsql.EntityFrameworkCore.PostgreSQL | **10.0.3** (2026-07-10, targets EF Core 10) | 2026-07-16 | nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL |
| Microsoft.EntityFrameworkCore.SqlServer | 10.0.10 (optional secondary) | 2026-07-16 | nuget.org/packages/Microsoft.EntityFrameworkCore.SqlServer |
| Aspire.AppHost.Sdk | **13.4.6** (2026-06-19) | 2026-07-16 | nuget.org/packages/Aspire.AppHost.Sdk |
| OpenTelemetry.Extensions.Hosting | **1.16.0** (2026-06-10) | 2026-07-16 | nuget.org/packages/OpenTelemetry.Extensions.Hosting |
| Duende IdentityServer | v8.x — **COMMERCIAL** (avoid) | 2026-07-16 | duende.software/products/identityserver |
| Keycloak (dev IdP) | **26.7.0** | 2026-07-16 | keycloak.org/downloads |
| OpenIddict (OSS, if self-issuing) | current, OSS | 2026-07-16 | documentation.openiddict.com |
| PostgreSQL (primary DB) | **18.4** (18.0 GA 2025-09-25, EOL ~2030) | 2026-07-16 | postgresql.org/support/versioning |
| SQL Server (optional) | **2025** GA Nov 2025 (ver 17), CU6 | 2026-07-16 | learn.microsoft.com/sql/sql-server |
| .NET MAUI | `net10.0` — Android/iOS/Mac Catalyst/Windows (**no Linux**) | 2026-07-16 | learn.microsoft.com/dotnet/maui/supported-platforms |
| WPF | on .NET 10 (Windows-only, LTS) | 2026-07-16 | learn.microsoft.com/dotnet/desktop/wpf |
| Blazor Web App | .NET 10 (SSR / Interactive Server / WASM / Auto) | 2026-07-16 | learn.microsoft.com/aspnet/core/blazor |
| xUnit | **v3 3.2.2** (v2 maintenance-only) | 2026-07-16 | xunit.net |
| Testcontainers for .NET | **4.13.0** | 2026-07-16 | dotnet.testcontainers.org |
| NetArchTest.Rules | 1.3.2 (2021, **stale — do not use**) | 2026-07-16 | nuget.org/packages/NetArchTest.Rules |
| ArchUnitNET | current (architecture tests) | 2026-07-16 | github.com/TNG/ArchUnitNET |
| Central Package Management | production-ready (NuGet 6.4+ / SDK 7+) | 2026-07-16 | learn.microsoft.com/nuget/consume-packages/central-package-management |

## Per-item notes

### Runtime, SDK, language
- **.NET 10 is LTS**, support ends **2028-11-14** — this is why it anchors the platform for a multi-year WMS build. Latest published is runtime 10.0.10 / SDK 10.0.302; the **build machine has SDK 10.0.301**, and we pin to it. Do not float to `latest` in CI — pin the SDK in `global.json` to keep the whole team and pipeline byte-reproducible.
- **C# 14** is the default language version for `net10.0`; no `<LangVersion>` override is required. Do not set `LangVersion=preview` — pin implicitly through the TFM.

### Web + OpenAPI
- ASP.NET Core 10 ships **built-in OpenAPI document generation** (`Microsoft.AspNetCore.OpenApi`) emitting **OpenAPI 3.1**. Use `AddOpenApi()` / `MapOpenApi()`.
- **`WithOpenApi()` is deprecated — diagnostic `ASPDEPR002`.** Do not call it; annotate endpoints via the in-box metadata APIs and document transformers instead. Treat `ASPDEPR002` as **build-error** in CI to prevent regressions.
- **Swashbuckle** is now community-maintained (v10) and no longer Microsoft-shipped. We do **not** take it as a dependency; the in-box generator + a static Scalar/Swagger-UI asset (dev-only) covers our needs.

### Data access + providers
- **EF Core 10.0.10** (2026-07-14) is the ORM. **Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3** (2026-07-10) is the **PRIMARY** provider and targets EF Core 10. **Microsoft.EntityFrameworkCore.SqlServer 10.0.10** is an **optional secondary** provider only.
- Provider choice must stay swappable: the Domain never references EF Core; provider-specific bits live behind the persistence adapter per module. This is what keeps the "don't lock to one DB" principle honest.

### Dev orchestration (Aspire)
- **Rebranded from ".NET Aspire" to just "Aspire"**, with the version **decoupled from .NET** — hence the jump to **13.x** (`Aspire.AppHost.Sdk 13.4.6`, 2026-06-19). **Package IDs are unchanged.**
- Aspire is **dev-time orchestration only**. The **AppHost is NOT a runtime dependency** — production runs the module host + Postgres directly. Nothing in shipped modules may reference AppHost packages; enforced by an architecture test.

### Observability
- **OpenTelemetry .NET 1.16.0** (`OpenTelemetry.Extensions.Hosting`, 2026-06-10). Traces/metrics/logs exported via OTLP. Correlation IDs (see architecture pins) ride the trace context so a warehouse operation can be followed end-to-end.

### Auth / identity
- **Duende IdentityServer v8.x is COMMERCIAL** (free only under the Community Edition revenue caps). **We avoid it.**
- Posture: ASP.NET Core acts as a **JWT resource server** consuming an **EXTERNAL OIDC** provider — **Keycloak 26.7.0** in dev. ASP.NET Core has built-in OIDC **client** handlers; *being your own token issuer* is a separate need.
- If we ever self-issue tokens, use **OpenIddict (OSS)** — not Duende, not a hand-rolled issuer.

### Databases
- **PostgreSQL 18.4** is primary (18.0 GA 2025-09-25, EOL ~2030) — long runway matching the .NET 10 LTS horizon.
- **SQL Server 2025** (GA Nov 2025, ver 17, CU6) is an **optional** deployment target for customers standardized on it; never the assumed default.

### Clients
- **MAUI** on `net10.0` supports **Android / iOS / Mac Catalyst / Windows**; **Linux is NOT official** — do not promise a Linux MAUI worker app.
- **WPF** on .NET 10 is supported, **Windows-only**, LTS — fits an in-warehouse admin/back-office station.
- **Blazor Web App** (.NET 10) render modes: **Static SSR / Interactive Server / WASM / Auto**. OIDC via **BFF** — tokens held **server-side in the auth cookie, never exposed to the browser**.

### Testing + tooling
- **xUnit v3 (3.2.2)** — v2 is maintenance-only; new test projects target v3.
- **Testcontainers for .NET 4.13.0** — real Postgres 18 in integration tests, no SQLite/in-memory substitution for data-layer behavior.
- **NetArchTest.Rules 1.3.2 is stale (last release 2021) — do not use.** Architecture rules use **ArchUnitNET** (module boundaries, Domain-has-no-EF/ASP.NET, AppHost-not-referenced).
- **Central Package Management** is production-ready (NuGet 6.4+ / SDK 7+); all versions live in `Directory.Packages.props`, none in individual `.csproj` files.

## Decisions derived from this research

1. **Avoid Duende IdentityServer** (commercial). Consume external OIDC (Keycloak 26.x) as a JWT resource server; reserve **OpenIddict (OSS)** for any future self-issuing. No commercial-license dependency enters the build.
2. **Use ArchUnitNET, not NetArchTest** — NetArchTest is stale (2021). Architecture tests are first-class and enforce module boundaries and the Domain-purity rules.
3. **Aspire 13.x is dev-time only.** Note the rebrand ("Aspire", not ".NET Aspire") and the decoupled version jump. AppHost is excluded from runtime; enforced by test.
4. **OpenAPI is in-box** (OpenAPI 3.1 via `Microsoft.AspNetCore.OpenApi`). **Do not use `WithOpenApi()` (ASPDEPR002)**; do not take a Swashbuckle dependency.
5. **Pin to installed SDK 10.0.301** via `global.json`; do not chase 10.0.302. Reproducibility over recency.
6. **PostgreSQL 18 is primary; SQL Server 2025 optional.** Keep the provider swappable behind the persistence adapter — Domain stays EF-free.
7. **Central Package Management** governs every version; this table is the reconciliation source for `Directory.Packages.props`.
