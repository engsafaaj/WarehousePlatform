# ADR-0006 — Tenancy scoping, persistence composition, permission model, and audit immutability

- Status: Accepted
- Date: 2026-07-16
- Supersedes/relates: ADR-0001 (architecture), ADR-0002 (database), ADR-0003 (authentication)

## Context
PHASE-02 introduces multi-tenant identity and security. We must decide how tenants are isolated, how the domain modules share (or don't share) a database context, how permissions are modeled, and how the audit trail is protected — all in a way that is testable and hard to get wrong as later modules add tenant data.

## Decision

1. **Tenant isolation = shared database + `OrganizationId` row scoping, enforced centrally.**
   Every tenant-owned entity implements `ITenantOwned`. `WarehouseDbContext` applies a global query
   filter on `OrganizationId` to *all* `ITenantOwned` types via a single loop, using the request's
   `ITenantContext` (derived from the validated JWT). Client-supplied organization ids are never used
   for authorization or filtering. A convention test asserts that any entity carrying an
   `OrganizationId` implements `ITenantOwned` (the audit log is the one documented exception — its org
   is nullable for platform actions, so it is filtered explicitly in its endpoint).
   Schema-per-org and database-per-org remain future options (ADR-0002) if a tenant requires it.

2. **One application `DbContext` (`WarehouseDbContext`) composed in `WarehousePlatform.Persistence`.**
   Rather than a context per module, a single context in a dedicated persistence assembly references
   the module domains and applies each module's `IEntityTypeConfiguration`. This keeps cross-aggregate
   transactions simple (important for the PHASE-04 ledger) and avoids multi-context coordination.
   Domain projects stay persistence-free; the composition coupling lives only in the persistence layer.

3. **Flat permission model.** Permissions are granular strings in a central catalog
   (`Permissions`), bundled by roles. Endpoints require a specific permission via a dynamic
   `perm:<permission>` policy provider. No dynamic policy engine, no per-field authorization. Platform
   administrators (a token claim) bypass permission checks; warehouse-scoped access is checked against
   the token's `warehouse_access` claims.

4. **Immutable audit trail.** `audit_log` is insert-only: `WarehouseDbContext.SaveChanges` throws if an
   audit row is modified or deleted, and writes audit rows for every `IAuditable` change in the same
   transaction as the change. It is separate from application logs.

## Consequences
- Tenant leakage is structurally prevented and covered by isolation + convention tests.
- A single context means module boundaries are enforced by discipline/tests, not by physical separation
  — acceptable for a modular monolith; revisit if a module is extracted to its own service.
- Optimistic concurrency uses a provider-neutral integer `Version` token (row-version hardening for the
  ledger is deferred to PHASE-04).

## Alternatives considered
- **Context per module**: cleaner boundaries but painful cross-module transactions and migrations; rejected for now.
- **Discriminator/tenant column without a global filter**: too easy to forget a `WHERE`; rejected.
- **Claims-only authorization without a permission catalog**: not introspectable, harder to seed/manage; rejected.
