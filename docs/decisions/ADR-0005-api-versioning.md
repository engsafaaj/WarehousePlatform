# ADR-0005 — API Versioning: URL Versioning /api/v1, OpenAPI 3.1 as Contract

- Status: **Accepted**
- Date: 2026-07-16
- Deciders: Principal Architect
- Related: ADR-0003, DEPENDENCIES (OpenAPI, SDK generator), TEST_STRATEGY (CON contract tests), QUALITY_GATES general gate

## Context

This is an **API-First** platform: the HTTP API is the product, consumed by first-party clients (WPF, MAUI, Blazor) and third-party integrations. We need a versioning scheme that is explicit, cache-friendly, trivially routable/observable, and obvious to external consumers, plus a machine-readable contract that drives both documentation and client SDK generation.

Stack pins: ASP.NET Core 10 with **in-box OpenAPI 3.1**; SDKs generated from OpenAPI (Kiota or NSwag, choice pending an ADR — ASSUMPTIONS A-13).

## Decision

- **URL path versioning:** the major version is in the path — `/api/v1/...`. A breaking change increments to `/api/v2` served alongside v1 during a deprecation window.
- **OpenAPI 3.1 is the authoritative contract.** The document is generated in-box by ASP.NET Core 10, committed to the repo (`openapi.json`), and validated in CI (pipeline stage 9). A diff against the committed contract flags any undocumented breaking change.
- **Contract tests** assert real responses conform to the published schema and that generated SDKs deserialize them (TEST_STRATEGY CON).
- **Client SDKs are generated from OpenAPI**, never hand-maintained in parallel with the server. Generator tool chosen in a follow-up ADR at PHASE-11 (Kiota vs NSwag).
- **Errors** use Problem Details (RFC 9457) as part of the contract; error shapes are versioned with the API.
- **Breaking-change policy:**

| Change | Breaking? | Handling |
|--------|-----------|----------|
| Add optional field / new endpoint / new enum value (tolerant readers) | No | ship in current version; note in release notes |
| Remove/rename field, change type, make optional→required, change status semantics, remove endpoint | Yes | new major version `/api/vN+1`; keep previous version through deprecation window; document in release notes + OpenAPI |
| Tighten validation that rejects previously-valid input | Yes | treat as breaking; new version or explicit migration note |
| Change auth scope/permission required | Yes (for consumers) | document + version if it breaks existing callers |

- **Deprecation:** a superseded version is announced with a sunset date (`Deprecation`/`Sunset` headers where applicable), kept running through the window, then removed. Only supported versions are documented as current.
- **Minor/patch evolution** within a major version is additive and backward-compatible only.

## Consequences

**Positive**
- `/api/v1` is unambiguous in routing, logs, traces, proxies, and to human consumers.
- Cache/proxy friendly (version is in the path, not a header).
- OpenAPI-as-contract makes SDKs a build artifact, not hand-written drift; contract tests catch accidental breaks (QUALITY_GATES general gate: "OpenAPI updated", "breaking changes documented").
- API-First discipline: the contract is reviewed as a first-class deliverable each phase.

**Negative / cost**
- Running two major versions during a deprecation window means maintaining both routes temporarily.
- URL versioning couples the version to the path (some purists prefer header/media-type versioning) — accepted for its operational clarity.
- Requires discipline to regenerate and commit `openapi.json` and to run the diff — automated in CI.

**Neutral**
- Header/media-type versioning remains possible for niche needs later, but path versioning is the default and the norm.

## Alternatives considered

| Alternative | Why not |
|-------------|---------|
| Header versioning (`Api-Version`) | Less visible, harder to cache/route/observe, easy for consumers to forget. |
| Media-type/content negotiation versioning (`Accept: application/vnd...v2`) | Powerful but obscure; higher consumer friction for a broad integration audience. |
| Query-string versioning (`?api-version=1`) | Pollutes URLs, weaker caching semantics, easy to omit. |
| No versioning ("just don't break") | Unrealistic for a long-lived integration platform; forces awkward backward-compat hacks. |
| Hand-written SDKs | Drift from the server contract; contradicts API-First; more maintenance for a solo maintainer. |

Reconsider if: a major consumer segment requires media-type versioning, or the SDK generator choice (Kiota vs NSwag) surfaces a constraint — handled in the PHASE-11 SDK-generator ADR.
