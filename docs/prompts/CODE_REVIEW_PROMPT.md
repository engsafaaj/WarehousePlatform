# CODE_REVIEW_PROMPT

Review the current diff for WarehousePlatform. Report findings as: `file:line — issue — required fix`. Order by severity. Do not rewrite the whole file; point to the smallest correct change.

## Architecture & purity
- **Domain purity**: Domain projects must not reference EF Core, ASP.NET Core, Npgsql, or any infrastructure. No `DbContext`, `[Column]`, `HttpContext`, or framework attributes in Domain. Entities enforce their own invariants; no anemic public setters that bypass rules.
- **No generic repository**: reject `IRepository<T>` / `Repository<T>`. Persistence is per-aggregate with intention-revealing methods. No `IQueryable` leaking out of Infrastructure into Application/API.
- **No business logic in controllers**: controllers/minimal-API handlers only bind, authorize, delegate to Application (command/query handler), and map results. Any branching business rule in a controller is a defect.
- **Layering**: Application depends on Domain abstractions, not Infrastructure. Check ArchUnitNET tests still cover the new types.

## Correctness invariants
- **decimal not double/float** for all quantity and money: qty `numeric(18,4)`, cost `numeric(18,6)`. Any `double`/`float` on a qty/money path is a defect. Watch implicit conversions and rounding.
- **UTC everywhere**: `DateTimeOffset`/UTC on storage and boundaries; no `DateTime.Now`, no local-time assumptions, no ambiguous `DateTime.UtcNow` used as local.
- **Idempotency**: sensitive/mutating operations (postings, receipts, issues, reversals) accept and honor an Idempotency-Key; a replayed key returns the original result and does not double-post.
- **Optimistic concurrency**: aggregates with concurrent access carry a row version; updates check it and surface ETag/If-Match; a lost update must fail with 409/412, not silently overwrite.
- **Tenant/warehouse scoping**: every query and mutation filters by `OrganizationId` (and `WarehouseId` where applicable). No cross-tenant read/write. Check that IDs come from the authenticated context, not from the request body.

## API & contracts
- **Problem Details (RFC 9457)** for all error responses; correct status codes; correlation id present; no stack traces or secrets in the response.
- **OpenAPI in sync**: new/changed endpoints reflected in the OpenAPI 3.1 document; breaking change ⇒ new `/api/vN`, not a mutation of the existing contract.
- **Mass assignment**: request DTOs expose only writable fields; no binding straight to domain entities; server-owned fields (Id, OrganizationId, timestamps, status) are never client-settable.
- **Validation** at the boundary; reject invalid input with 400 + Problem Details before it reaches the domain.

## Safety & hygiene
- **No secrets** in code, config, or tests (keys, passwords, connection strings, tokens). Use user-secrets/env.
- **Tests present**: new domain rule ⇒ unit test; new endpoint ⇒ integration test; concurrency/idempotency paths have their own tests. No feature merged without tests in the same diff.
- **Logging**: structured, correlated, no sensitive data (tokens, PII, full payloads) in logs.
- **Migrations**: descriptive name, reviewed SQL, applies cleanly from empty DB, no data-loss column drops without a plan.

## Verdict
State APPROVE / REQUEST-CHANGES with the blocking items listed first.
