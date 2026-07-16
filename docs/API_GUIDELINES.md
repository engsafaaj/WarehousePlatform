# WarehousePlatform — API Guidelines

> Status: Baseline · Last updated: 2026-07-16 · Owner: API Platform
> Contract format: **OpenAPI 3.1** (in-box `Microsoft.AspNetCore.OpenApi`). `WithOpenApi(...)` is **deprecated** — do not use it.

---

## 1. Style: Controllers first, Minimal APIs rarely

| Surface | Implementation |
|---|---|
| Public business API (the large surface: catalog, inbound, inventory, outbound, …) | **MVC Controllers** — mature model binding, filters, versioning, ProblemDetails integration, conventions |
| Health, readiness, liveness, simple internal probes | **Minimal APIs** (`MapGet("/health/live")`) |
| Anything justified as trivial + stable | Minimal API, only with reviewer sign-off |

Rationale: the public surface benefits from filters (idempotency, ETag, authz policies) and attribute routing/versioning that controllers make ergonomic. Minimal APIs stay for endpoints with no cross-cutting needs.

**OpenAPI wiring:** `builder.Services.AddOpenApi()` + document/operation **transformers** for shared metadata (error schemas, security schemes, versioning). Serve at `/openapi/v{version}.json` via `app.MapOpenApi()`. No `WithOpenApi`.

---

## 2. Versioning

- **URL versioning:** `/api/v1/...`. Version is mandatory, not defaulted.
- One OpenAPI document per version: `/openapi/v1.json`.
- Additive changes (new optional field, new endpoint) are **non-breaking** and ship within `v1`.
- Breaking changes (remove/rename field, change type, tighten validation, change semantics) require **`v2`**. `v1` and `v2` run side by side.

### Breaking-change policy
| Change | Breaking? | Action |
|---|---|---|
| Add optional response field | No | ship in v1 |
| Add optional request field | No | ship in v1 |
| Add new endpoint | No | ship in v1 |
| Remove/rename field | Yes | new version |
| Make optional field required | Yes | new version |
| Change field type / units / precision | Yes | new version |
| Change error code meaning | Yes | new version |
| Add new error code | No | document it |

Deprecation: mark old version `Deprecation` + `Sunset` headers; minimum **12-month** sunset window for integration clients. Announce via changelog + `deprecated: true` in OpenAPI.

---

## 3. Resources & HTTP methods

| Method | Use | Idempotent? |
|---|---|---|
| GET | read collection/resource | yes (never mutates) |
| POST | create; **domain actions** (`/receipts/{id}/post`) | no (guard with Idempotency-Key) |
| PUT | full replace of a resource | yes |
| PATCH | partial update (JSON Merge Patch) | no |
| DELETE | deactivate/soft-delete master data only | yes |

- Nouns for resources, plural: `/api/v1/items`, `/api/v1/receipts`.
- **Actions that aren't CRUD** are sub-resource POSTs expressing the domain verb: `POST /api/v1/receipts/{id}/post`, `POST /api/v1/pick-lists/{id}/confirm`, `POST /api/v1/shipments/{id}/confirm`, `POST /api/v1/adjustments/{id}/approve`. This keeps posting/confirming/approving as first-class, permissioned, idempotent operations.
- No verbs in resource names for plain CRUD (`/getItems` is wrong).

---

## 4. Response envelopes

### 4.1 Success
Return the resource/collection directly (no wrapper noise). Collections carry pagination metadata.

```json
// GET /api/v1/items?page=1&pageSize=50
{
  "items": [
    { "id": "018f...", "sku": "WIDGET-01", "name": "Widget", "isActive": true }
  ],
  "page": 1,
  "pageSize": 50,
  "totalCount": 1234,
  "totalPages": 25,
  "nextPageToken": "eyJvIjoxMDB9"
}
```

### 4.2 Errors — Problem Details (RFC 9457)
**All** non-2xx responses are `application/problem+json`, with a **stable machine-readable `code`**.

```json
{
  "type": "https://errors.warehouseplatform.io/inventory/negative-stock",
  "title": "Operation would drive stock negative",
  "status": 409,
  "detail": "Issuing 10 EA of WIDGET-01 from A-01-01 exceeds available 3 EA.",
  "code": "INV_NEGATIVE_STOCK",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "correlationId": "b3f1c2a4-...",
  "docs": "https://docs.warehouseplatform.io/errors/INV_NEGATIVE_STOCK",
  "errors": {
    "quantity": ["Requested 10 exceeds available 3"]
  }
}
```

| Field | Meaning |
|---|---|
| `type` | URI categorizing the error |
| `title` | short, stable, human summary |
| `status` | HTTP status |
| `detail` | contextual, human-readable (safe to show users) |
| `code` | **stable machine code** clients branch on (never changes meaning) |
| `traceId` | W3C trace id (OTEL) |
| `correlationId` | client-supplied or server-generated request correlation |
| `docs` | link to error documentation |
| `errors` | per-field validation details (object of field→messages) |

**Rules:** never leak stack traces, SQL, or internal exception text to clients in prod. `detail` is curated. Unhandled exceptions map to `500 INTERNAL_ERROR` with a generic detail + traceId only.

### 4.3 Status → scenario map
| Scenario | Status | Example `code` |
|---|---|---|
| Success (read/update) | 200 | — |
| Created | 201 (+ `Location`) | — |
| Accepted (async job) | 202 (+ job link) | — |
| Validation error (shape) | 400 | `VALIDATION_ERROR` |
| Unauthenticated | 401 | `AUTH_UNAUTHENTICATED` |
| Forbidden (role/scope) | 403 | `AUTH_FORBIDDEN_SCOPE` |
| Not found | 404 | `RESOURCE_NOT_FOUND` |
| Business rule violation | 409 or 422 | `INV_NEGATIVE_STOCK` |
| Concurrency conflict | 409 | `CONCURRENCY_CONFLICT` |
| Idempotency conflict | 409 | `IDEMPOTENCY_CONFLICT` |
| Payload too large | 413 | `REQUEST_TOO_LARGE` |
| Rate limited | 429 (+ `Retry-After`) | `RATE_LIMITED` |
| Server error | 500 | `INTERNAL_ERROR` |

We use **409** for state/conflict violations (concurrency, idempotency, would-go-negative) and **422** for semantically-invalid-but-well-formed business input where no conflict exists. Documented per endpoint.

---

## 5. Query conventions

| Concern | Convention | Cap |
|---|---|---|
| Pagination | `?page=1&pageSize=50` (offset) **or** `?pageToken=...` (keyset) | `pageSize` max **200**, default 50 |
| Large datasets | **keyset / continuation token** (`nextPageToken`) — mandatory for ledger, balances, audit | offset paging blocked past page 1000 |
| Sorting | `?sort=name,-createdAtUtc` (`-` = desc) | max 3 sort keys, whitelist fields only |
| Filtering | explicit params `?status=posted&warehouseId=...` | whitelisted fields; no arbitrary SQL |
| Search | `?q=widget` (server decides fields) | min 2 chars |
| Field selection | `?fields=id,sku,name` | whitelist |
| Date ranges | `?postedFrom=2026-07-01T00:00:00Z&postedTo=...` (UTC ISO-8601) | max range enforced per resource (e.g. ledger 92 days) |

**Hard caps to prevent million-row pulls:** no unbounded queries. Every list endpoint enforces `pageSize` cap + a max scan window. Ledger/balance/audit exports over the cap must go through the **async export job** (§8), returning `202` + a job you poll, not a synchronous megaresponse.

---

## 6. Concurrency (optimistic)

- Every mutable resource returns an **`ETag`** (its row-version/`xmin`).
- Updates/posts on sensitive resources **require `If-Match`**. Missing → `428 Precondition Required`; mismatch → `409 CONCURRENCY_CONFLICT`.
- Server never does last-write-wins on aggregates.
- **Transaction boundary = one use case.** A post/confirm/transfer is a single DB transaction: append ledger + upsert balance + write outbox, all-or-nothing.
- **Retries:** clients may retry only on transient (`503`, `429`, network) — always safe because sensitive ops carry an Idempotency-Key. Never auto-retry a `409`/`422`/`400`.

```
PUT /api/v1/items/018f...
If-Match: "xmin:8123"      → 200 (new ETag "xmin:8124")  |  409 CONCURRENCY_CONFLICT
```

---

## 7. Idempotency

Sensitive, non-GET operations **require** an `Idempotency-Key` header:
`post receipt`, `post/confirm issue`, `confirm pick`, `confirm ship`, `transfer`, `adjust`, and inbound `webhook` processing.

| Rule | Detail |
|---|---|
| Header | `Idempotency-Key: <client-generated uuid>` (per logical operation) |
| Semantics | same key + same request body → returns the **original** result, no second movement |
| Conflict | same key + **different** body → `409 IDEMPOTENCY_CONFLICT` |
| Storage | `platform.idempotency_keys (organization_id, operation, idempotency_key, request_hash, response_status, response_body, created_at_utc)` unique on `(org, operation, key)` |
| TTL | keys retained **24 h** (configurable); after TTL a reused key is treated as new |
| Scope | scoped per org + operation so keys never collide across tenants |

The key is captured by a filter that (1) looks up prior result → replay, (2) hashes body to detect conflict, (3) on success stores status+body in the same transaction as the operation.

```
POST /api/v1/receipts/018f.../post
Idempotency-Key: 7c9e...        # first call posts; retries return the same 200
```

---

## 8. Bulk & background operations

| Bulk op | Small (sync) | Large (async job) |
|---|---|---|
| Import items | ≤ 500 rows: `POST /items/bulk` → per-row result | file/large: `POST /items/import` → `202` + jobId |
| Opening balances | small inline | large → import job |
| Label generation | inline | batch → job |
| Bulk status change | ≤ 500 | job |
| Cycle count upload | inline | job |
| Barcode lookups | `POST /items/barcode-lookup` (array in, array out) | — |

- **Per-row results:** bulk endpoints return a result array with per-item `index`, `status`, and `code` on failure — partial success is explicit, never silently dropped.
- **Big ops = background jobs.** Return `202 Accepted` + `{ "jobId": "...", "statusUrl": "/api/v1/jobs/{id}" }`. Client polls; job carries progress, result summary, and a downloadable error report. Jobs run in the Worker host.
- Bulk mutating ops still honor Idempotency-Key at the batch level.

---

## 9. Events & integration

| Mechanism | Use |
|---|---|
| **Domain events (in-module)** | side effects within the same module/transaction |
| **Outbox** | anything leaving the process (webhooks, integration messages) — written in the same txn as the state change, dispatched reliably by the Worker |
| **Webhooks** | outbound to subscribers: **signed** (HMAC over body + timestamp header), retried with backoff, **replayable**, **dedupe** via event id |
| **Inbound integration** | idempotent endpoints (Idempotency-Key), validated + authz'd like any API |

Webhook delivery guarantees: at-least-once; subscribers **must** dedupe on `eventId`. Signature header `X-WP-Signature: t=...,v1=hex(hmac)`; reject stale timestamps (replay window 5 min). Failed deliveries retry with exponential backoff and are visible/replayable via the Integrations API.

---

## 10. SDK generation

- The OpenAPI 3.1 doc is the source for generated typed clients: **WPF, MAUI, Blazor** consume codegen output (Kiota or NSwag) — no hand-written HTTP.
- Codegen runs in CI; a client that would break against a contract change fails the build. This is the API-First contract test in practice.
- Generated clients propagate `correlationId` and handle ProblemDetails `code` branching.

---

## 11. Error-code catalog (starter)

Stable machine codes. Adding codes is non-breaking; changing a code's meaning is breaking.

| Code | HTTP | Meaning |
|---|---|---|
| `VALIDATION_ERROR` | 400 | Request shape/range invalid (see `errors`) |
| `AUTH_UNAUTHENTICATED` | 401 | Missing/invalid token |
| `AUTH_FORBIDDEN_SCOPE` | 403 | Authenticated but lacks permission or org/warehouse scope |
| `RESOURCE_NOT_FOUND` | 404 | Resource does not exist (or not in caller's scope) |
| `CONCURRENCY_CONFLICT` | 409 | `If-Match` row version stale |
| `IDEMPOTENCY_CONFLICT` | 409 | Same Idempotency-Key, different payload |
| `INV_NEGATIVE_STOCK` | 409 | Operation would drive available/on-hand negative |
| `INV_LEDGER_IMMUTABLE` | 409 | Attempt to mutate an append-only ledger entry |
| `INV_INSUFFICIENT_AVAILABLE` | 409 | Reservation/pick exceeds available |
| `INV_STATUS_TRANSITION_INVALID` | 422 | Illegal stock-status change |
| `INBOUND_RECEIPT_ALREADY_POSTED` | 409 | Receipt already posted |
| `OUTBOUND_PICK_ALREADY_CONFIRMED` | 409 | Pick already confirmed |
| `OUTBOUND_SHIP_ALREADY_CONFIRMED` | 409 | Shipment already confirmed |
| `ADJUSTMENT_REASON_REQUIRED` | 422 | Adjustment/reversal missing reason code |
| `APPROVAL_SELF_NOT_ALLOWED` | 403 | Approver cannot approve own operation (SoD) |
| `TENANT_SCOPE_VIOLATION` | 403 | OrganizationId/WarehouseId outside caller scope |
| `REQUEST_TOO_LARGE` | 413 | Payload exceeds limit |
| `RATE_LIMITED` | 429 | Too many requests (see `Retry-After`) |
| `PRECONDITION_REQUIRED` | 428 | Missing `If-Match` on a guarded update |
| `INTERNAL_ERROR` | 500 | Unhandled server error (generic detail only) |

---

## 12. Worked examples

**Post a receipt (idempotent, concurrency-guarded):**
```
POST /api/v1/receipts/018f2c.../post
Authorization: Bearer <jwt>
Idempotency-Key: 7c9e6679-7425-40de-944b-e07fc1f90ae7
If-Match: "xmin:5567"
Content-Type: application/json

{ "postedAtUtc": "2026-07-16T09:00:00Z", "reasonCode": null }
```
```
201 Created
Location: /api/v1/receipts/018f2c...
ETag: "xmin:5601"
{ "id": "018f2c...", "number": "RCV-2026-000123", "status": "posted",
  "ledgerEntryIds": ["018f2d...","018f2e..."] }
```

**Business-rule failure (negative stock):**
```
409 Conflict
Content-Type: application/problem+json
{ "code": "INV_NEGATIVE_STOCK", "status": 409,
  "title": "Operation would drive stock negative",
  "detail": "Issuing 10 EA of WIDGET-01 exceeds available 3 EA.",
  "traceId": "00-4bf9...-01", "correlationId": "b3f1...",
  "docs": "https://docs.warehouseplatform.io/errors/INV_NEGATIVE_STOCK" }
```
