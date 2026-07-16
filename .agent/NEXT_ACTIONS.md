# Next Actions

Immediate, ordered next steps. This is **PHASE-03** — do not start without an explicit instruction.

## Carry-over (small, do opportunistically)
- **Aspire AppHost** (Docker env): orchestrate Postgres + Keycloak + API + otel dashboard; verify the Docker-gated `DatabaseMigrationTests` actually runs on CI.
- **Deferred from PHASE-02**: direct per-user permission grants (roles-only today), service-client secret **rotation** endpoint, user PATCH (activate/deactivate) endpoint, organization GET-by-id/PATCH endpoints. Add when needed or in a hardening pass.
- **Keycloak dev realm**: document/scaffold a realm + client + test users so `/me` can be exercised end-to-end against a real IdP (token-claim mapping: `org_id`, `permission`, `platform_admin`, `warehouse_access`).

## PHASE-03 — Catalog & Warehouse Topology
1. **Catalog module**: Item/SKU, categories, multiple barcodes, UOM + conversions (prevent circular/illogical), packaging levels. Tracking flags (serial/lot/expiry) — **correctable only before movements exist**, controlled migration after.
2. **Warehouses module**: Site → Warehouse → Zone → Aisle → Rack → Level → Bin/Location, docks, staging/quarantine/damaged areas; location attributes (type, capacity, allowed items, pick/putaway flags, barcode).
3. **Reason codes** catalog.
4. All entities `ITenantOwned` (inherit tenant isolation automatically); permission-guarded CRUD (add `catalog.*`, `warehouse.*` permissions to `Permissions`).
5. Initial import/export (CSV) for items and locations.
6. OpenAPI documented; tests with the code (incl. tenant-isolation on the new entities via the existing convention test).

## Pending decisions
- Client SDK generator: Kiota vs NSwag (ADR before PHASE-11).
- Self-hosted OIDC issuance via OpenIddict — only if required.

## Reminders
- One phase per session. Tests with code. Quality Gate before advancing.
- New tenant entity? Implement `ITenantOwned` (the convention test enforces it). Run tests with `dotnet run --project <test-project>`. Update all memory files + CHANGELOG at session end.
