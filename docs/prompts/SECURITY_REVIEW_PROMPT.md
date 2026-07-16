# SECURITY_REVIEW_PROMPT

Perform a security review of the current WarehousePlatform diff (or the named module). Map every finding to an OWASP API Security Top 10 (2023) category and the project SECURITY_MODEL. Report as: `severity — API#: category — location — issue — fix`.

## API1 Broken Object Level Authorization (BOLA)
- Every resource fetched/mutated by id is checked against the caller's `OrganizationId` (and `WarehouseId`/warehouse-scoped access where applicable). No IDOR: changing an id in the URL must not return another tenant's data.
- Ids used for authorization come from the token/context, never from request body or headers.

## API2 Broken Authentication
- JWT validated as a resource server: issuer, audience, signature (JWKS), expiry, `nbf`. No `ValidateIssuer=false`/disabled validation. Clock skew bounded.
- Token storage rules honored on clients: WPF → secure Windows storage (DPAPI/credential locker); MAUI → SecureStorage; Blazor → server-side/BFF, never in browser-accessible JS. No tokens in URLs or logs.

## API3 Broken Object Property Level Authorization
- Mass assignment: DTOs expose only writable properties; server-owned fields (status, OrganizationId, timestamps, row version, computed balances) are not client-settable.
- Excessive data exposure: responses omit internal/sensitive fields; no leaking of other tenants' aggregates in list endpoints.

## API4 Unrestricted Resource Consumption
- Rate limiting present on public/auth and expensive endpoints; pagination enforced with max page size; bulk/import/export endpoints bounded and permissioned.
- No unbounded queries; background export jobs are throttled and scoped.

## API5 Broken Function Level Authorization
- Every endpoint has an explicit authorization policy (permission/role), including admin/maintenance/reversal/posting endpoints. No endpoint relies on "UI hides it". Function-level permissions distinct from object-level.

## API6 Unrestricted Access to Sensitive Business Flows
- Sensitive flows (postings, reversals, adjustments, stock unblock, price/cost changes) require appropriate permission, are idempotent, and are audited. Reversal/adjustment approval workflows enforced where the domain requires them.

## API7 Server Side Request Forgery
- Integration clients/webhooks: outbound URLs validated/allow-listed; no user-controlled URL fetched without checks; webhook signatures generated/verified.

## API8 Security Misconfiguration
- Security headers set (HSTS, X-Content-Type-Options, frame options/CSP as applicable). CORS locked to known origins. Detailed errors suppressed in production (Problem Details only, no stack traces). TLS enforced. Secrets from env/secret store, none in repo.

## API9 Improper Inventory Management
- API versions documented; deprecated endpoints tracked; OpenAPI matches deployed surface; no stray debug/test endpoints exposed.

## API10 Unsafe Consumption of APIs
- Data from external integrations validated before use; timeouts and failure handling on integration clients.

## Cross-cutting (project SECURITY_MODEL)
- **Tenant/warehouse scope leaks**: prove isolation with a test — user of Org A cannot read/write Org B, warehouse-scoped user cannot act outside assigned warehouses.
- **Input validation** at all trust boundaries.
- **Audit log**: sensitive actions recorded (who, what, when, org, correlation id) and immutable.
- **No sensitive data in logs**: no tokens, secrets, full PII, or full request bodies. Correlation ids OK.

## Verdict
PASS / FAIL. List blocking (High/Critical) issues first with exploit sketch and fix.
