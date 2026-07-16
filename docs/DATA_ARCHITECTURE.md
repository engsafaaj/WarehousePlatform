# WarehousePlatform — Data Architecture

> Status: Baseline · Last updated: 2026-07-16 · Owner: Database Engineering
> Primary: **PostgreSQL 18** (Npgsql + EF Core 10). Optional secondary: **SQL Server 2025**.

---

## 1. Provider strategy — Postgres primary, SQL Server optional

PostgreSQL 18 is the production database. SQL Server 2025 is a supported secondary provider for customers who mandate it. Supporting two providers **constrains** how we use EF Core:

| Rule | Reason |
|---|---|
| **Provider-neutral EF only in shared/domain-facing code.** No raw SQL with provider-specific syntax in Application/Domain. | Same code must translate on both providers |
| Provider-specific optimizations (e.g. Postgres `jsonb`, `xmin`, `BRIN`; SQL Server `rowversion`, columnstore) live behind **per-provider `IEntityTypeConfiguration`** and are selected at `DbContext` build time. | Isolate divergence to Infrastructure |
| Concurrency token abstracted (`RowVersion`) — Postgres maps to `xmin` (system column), SQL Server maps to `rowversion`. | See §9 |
| No `FromSqlRaw` with dialect features in cross-provider paths; if needed, provide both variants and select by provider. | Portability |
| Migrations are generated **per provider** into separate migration assemblies. | DDL differs |

Domain never sees any of this: Domain has no EF types at all (see ARCHITECTURE §3).

---

## 2. Naming conventions

| Object | Convention | Example |
|---|---|---|
| Schema | one **schema per module**, module name lowercased | `inventory`, `catalog`, `outbound` |
| Table | `snake_case`, **plural** | `inventory.stock_ledger_entries` |
| Column | `snake_case`, singular | `organization_id`, `posted_at_utc` |
| PK column | `id` | `id uuid` |
| FK column | `<referenced_singular>_id` | `item_id`, `location_id` |
| Index | `ix_<table>_<cols>` | `ix_stock_ledger_entries_org_item_loc` |
| Unique index | `ux_<table>_<cols>` | `ux_items_org_sku` |
| Check constraint | `ck_<table>_<rule>` | `ck_stock_ledger_entries_qty_nonzero` |
| FK constraint | `fk_<table>_<ref>` | `fk_receipts_org` |

**Why schema-per-module over table-prefixes:** schemas give us (a) a hard, greppable module boundary the DB enforces, (b) clean per-module migration histories, (c) an easy path to *schema-per-org* later, and (d) simple `GRANT` scoping if we ever split DB roles per module. Table prefixes give none of the enforcement and clutter names.

EF is configured with a Postgres snake_case naming convention (`UseSnakeCaseNamingConvention`) so C# `PascalCase` maps automatically; overrides only where needed.

---

## 3. Primary key strategy — UUID v7

**Decision: `uuid` primary keys populated with UUID v7 (time-ordered), generated in the application** (`Guid.CreateVersion7()`, .NET 10).

| Option | Verdict |
|---|---|
| `bigint` identity | Rejected as default: DB-generated → round-trips, hard across shared-DB multi-tenant merges/imports, leaks row counts, painful for client-generated ids and offline mobile capture |
| UUID v4 (random) | Rejected: random → index fragmentation, bad B-tree locality on the hot ledger |
| **UUID v7 (time-ordered)** | **Chosen**: client-generatable (mobile scanners can mint ids offline), globally unique across orgs/imports/providers, monotonic-ish → good index locality, no info leak of counts |

Exceptions where a human-facing **sequential number** is required (receipt no., order no., adjustment no.) we keep the UUID `id` as PK **and** add a separate `number` column with a **per-org sequence** (see §6). The UUID is the identity; the number is a scoped business label.

---

## 4. Decimal precision standards

`decimal`/`numeric` everywhere for quantities and money. Never `float`/`double` for stock or cash.

| Concept | Type | Rationale |
|---|---|---|
| Quantity (stock, ledger delta, balance) | `numeric(18,4)` | 4 dp covers eaches, weights, volumes, and common UoM conversions (e.g. 0.0010 kg) without overflow up to 99,999,999,999,999.9999 |
| Unit price / sell price | `numeric(18,4)` | 4 dp standard for pricing |
| Unit cost / landed cost | `numeric(18,6)` | 6 dp: costs get divided across UoM conversions and allocations; extra precision prevents rounding drift before rounding at posting |
| Monetary amount (extended, totals) | `numeric(19,4)` | 4 dp money; wider integer part for large totals |
| Conversion factor (UoM) | `numeric(18,6)` | conversions can be fine-grained |
| Percentage (tax, tolerance) | `numeric(9,6)` | e.g. 0.150000 = 15% |

Rounding: **round only at posting/settlement** using banker's rounding (`MidpointRounding.ToEven`), documented per operation. Intermediate math keeps full precision. Currency scale is validated against the org currency (most are 2 dp for display; storage keeps 4).

---

## 5. Timestamps, concurrency, soft-delete, archive

### 5.1 Timestamps (UTC)
- All time columns store UTC: type `timestamptz` (Postgres) / `datetime2` + UTC convention (SQL Server). Suffix `_utc`.
- Standard audit columns on mutable tables: `created_at_utc`, `created_by`, `updated_at_utc`, `updated_by`.
- Display-time zone conversion happens in the client/API per the user's tz (from Organizations/IdentityAccess), **never** in storage.

### 5.2 Concurrency token
- Every **mutable aggregate root** table carries a concurrency token.
  - Postgres: use the system `xmin` column mapped as `IsRowVersion()` (no extra column).
  - SQL Server: a `rowversion` column named `row_version`.
- The API surfaces it as an **ETag / If-Match** (see API_GUIDELINES §concurrency). Mismatch → `409 CONCURRENCY_CONFLICT`.
- **Append-only tables (ledger, audit) need no concurrency token** — they are never updated.

### 5.3 Soft-delete policy
- Soft-delete (`is_deleted`, `deleted_at_utc`, `deleted_by`) is allowed **only** for master/reference data that can be deactivated: items, locations, users, webhook subscriptions.
- **NEVER** soft-delete or hard-delete posted financial/inventory movements. Ledger and audit entries are immutable and permanent. A "correction" is a **new reversing ledger entry**, not a delete/update.
- Deactivation of master data is `is_active = false` (business state), distinct from `is_deleted` (record hidden). Prefer `is_active` where the concept is "no longer usable" but history must remain joinable.

### 5.4 Archive strategy
- Hot data stays in the operational schema. The ledger grows unbounded; we archive **by time-range partitioning** (Postgres declarative partitioning on `posted_at_utc`, monthly). Old partitions are detached and moved to cheaper storage / a read replica; balance projection is unaffected because it is maintained forward.
- Audit log: partitioned monthly; retained per compliance policy (default 7 years), then exported to WORM storage before partition drop.

---

## 6. Constraints, indexes, uniqueness

### 6.1 Foreign keys
- FKs **within a module's schema** are enforced in the DB.
- **No cross-module FKs.** Cross-module references (e.g. ledger → `item_id` in Catalog) store the id but are **not** FK-constrained at the DB; referential integrity across modules is a domain concern, verified by contracts and tests. This keeps module seams extractable (ARCHITECTURE §2).

### 6.2 Uniqueness (business scope)
| Rule | Constraint |
|---|---|
| SKU unique per org | `ux_items_org_sku (organization_id, sku)` |
| Barcode/GTIN unique per org | `ux_item_barcodes_org_barcode (organization_id, barcode)` |
| Location code unique per warehouse | `ux_locations_wh_code (warehouse_id, code)` |
| Receipt number unique per org | `ux_receipts_org_number (organization_id, number)` |
| Idempotency key unique per org+operation | `ux_idempotency_org_op_key (organization_id, operation, idempotency_key)` |

Per-org sequential numbers: a `numbering` table or per-org Postgres sequence keyed `(organization_id, sequence_name)`, allocated inside the posting transaction.

### 6.3 Check constraints (examples)
- `ck_stock_ledger_entries_qty_nonzero`: `quantity_delta <> 0`
- `ck_stock_balances_qty_nonneg`: `quantity_on_hand >= 0` (available may differ; on-hand never negative)
- `ck_items_precision`: UoM/precision sanity
- Enum-like columns use a `text` + check constraint (or a lookup table) rather than provider-specific enum types (portability).

### 6.4 Index strategy (tied to query patterns)
Indexes exist to serve named queries, not "just in case".

| Query pattern | Index |
|---|---|
| Balance lookup by org+item+location+status | `ux_stock_balances (organization_id, item_id, location_id, stock_status)` (also the natural key) |
| Ledger reconciliation / rebuild for a scope | `ix_stock_ledger_entries (organization_id, item_id, location_id, stock_status, posted_at_utc)` |
| Ledger by source document (idempotency/trace) | `ix_stock_ledger_entries (organization_id, source_type, source_id)` |
| Ledger append time-range / partition pruning | partition key `posted_at_utc` + `ix ... (posted_at_utc)` |
| Item search by org | `ux_items_org_sku`, plus trigram/`GIN` on name for search (Postgres-only, behind provider config) |
| Tenant scans everywhere | leading `organization_id` on virtually every index |

Rule: **every index leads with `organization_id`** (the tenant discriminator) so row-scoped queries stay sargable and tenant-isolated.

---

## 7. The Inventory Ledger (centerpiece)

**Append-only, immutable, the single source of truth for stock.** Every quantity change is a ledger entry. Balances are a *projection* of the ledger and can be fully rebuilt.

### 7.1 `inventory.stock_ledger_entries` (DDL sketch, Postgres)

```sql
CREATE TABLE inventory.stock_ledger_entries (
    id                uuid          NOT NULL,          -- UUID v7, app-generated
    organization_id   uuid          NOT NULL,
    warehouse_id      uuid          NOT NULL,
    location_id       uuid          NOT NULL,
    item_id           uuid          NOT NULL,
    lot_id            uuid          NULL,              -- when lot-tracked
    serial_id         uuid          NULL,              -- when serial-tracked
    stock_status      text          NOT NULL,          -- available|held|quarantine|in_transit|scrap
    uom               text          NOT NULL,          -- stocking UoM at time of posting
    quantity_delta    numeric(18,4) NOT NULL,          -- signed: +receipt, -issue
    unit_cost         numeric(18,6) NULL,              -- costing at posting (nullable for non-costed moves)

    movement_type     text          NOT NULL,          -- receipt|issue|transfer_in|transfer_out|
                                                        -- adjustment|count|return|reversal|status_change
    source_type       text          NOT NULL,          -- receipt|shipment|adjustment|count|transfer|rma
    source_id         uuid          NOT NULL,          -- the posting document id
    source_line_id    uuid          NULL,
    reversal_of_id    uuid          NULL,              -- set when this entry reverses another

    posted_at_utc     timestamptz   NOT NULL,          -- business posting time
    recorded_at_utc   timestamptz   NOT NULL DEFAULT now(),  -- physical insert time
    posted_by         uuid          NOT NULL,
    correlation_id    text          NULL,              -- request/trace correlation
    reason_code       text          NULL,              -- required for adjustments/reversals
    note              text          NULL,

    CONSTRAINT pk_stock_ledger_entries PRIMARY KEY (id),
    CONSTRAINT ck_stock_ledger_entries_qty_nonzero CHECK (quantity_delta <> 0)
) PARTITION BY RANGE (posted_at_utc);
-- monthly partitions: stock_ledger_entries_2026_07, ...

CREATE INDEX ix_sle_balance_key ON inventory.stock_ledger_entries
    (organization_id, item_id, location_id, stock_status, posted_at_utc);
CREATE INDEX ix_sle_source ON inventory.stock_ledger_entries
    (organization_id, source_type, source_id);
CREATE INDEX ix_sle_reversal ON inventory.stock_ledger_entries (reversal_of_id)
    WHERE reversal_of_id IS NOT NULL;
```

**Immutability enforcement:**
- No `UPDATE`/`DELETE` grants on the table for the app role — only `INSERT`/`SELECT`. Enforced by DB `GRANT` and by an `UPDATE`/`DELETE`-blocking trigger (belt and suspenders).
- Corrections = insert a **reversal** entry (`movement_type='reversal'`, `reversal_of_id` set, opposite-signed delta) plus a fresh correct entry. History is never mutated.
- Application error code `INV_LEDGER_IMMUTABLE` is returned if any code path attempts mutation.

### 7.2 `inventory.stock_balances` (projection)

Rebuildable, reconcilable rollup of the ledger by natural key.

```sql
CREATE TABLE inventory.stock_balances (
    organization_id     uuid          NOT NULL,
    warehouse_id        uuid          NOT NULL,
    location_id         uuid          NOT NULL,
    item_id             uuid          NOT NULL,
    lot_id              uuid          NULL,
    stock_status        text          NOT NULL,
    uom                 text          NOT NULL,

    quantity_on_hand    numeric(18,4) NOT NULL DEFAULT 0,   -- SUM(quantity_delta)
    quantity_reserved   numeric(18,4) NOT NULL DEFAULT 0,   -- from reservations
    quantity_available  numeric(18,4) GENERATED ALWAYS AS   -- on_hand - reserved
                          (quantity_on_hand - quantity_reserved) STORED,

    last_ledger_id      uuid          NOT NULL,   -- last entry folded in (watermark)
    last_posted_at_utc  timestamptz   NOT NULL,
    entry_count         bigint        NOT NULL DEFAULT 0,    -- entries folded, for reconciliation
    updated_at_utc      timestamptz   NOT NULL DEFAULT now(),

    CONSTRAINT pk_stock_balances PRIMARY KEY
        (organization_id, item_id, location_id, coalesce_lot, stock_status),
    CONSTRAINT ck_stock_balances_qty_nonneg CHECK (quantity_on_hand >= 0)
);
```
(Natural key uses a `coalesce(lot_id, '00000000-…')` expression column for null-safe uniqueness.)

**Maintenance:**
- **Forward path (hot):** when a ledger entry is appended in the posting transaction, the balance row is upserted (`INSERT ... ON CONFLICT DO UPDATE SET quantity_on_hand = quantity_on_hand + excluded.delta, entry_count = entry_count + 1, last_ledger_id = ...`). Same transaction → always consistent.
- **Rebuild path:** `TRUNCATE stock_balances; INSERT ... SELECT ... GROUP BY key FROM stock_ledger_entries;` fully reconstructs from the ledger. Used for recovery and verification.
- **Reconciliation job (background):** periodically recompute `SUM(quantity_delta)` per key from the ledger and compare to the projection. Any mismatch increments a `reconciliation_drift` metric and raises an alert (see OBSERVABILITY). Because the ledger is the truth, the projection is always the side that gets corrected.

```mermaid
graph LR
    OP[Posting operation<br/>receipt/issue/adjust/transfer] -->|INSERT append-only| L[(stock_ledger_entries)]
    OP -->|UPSERT same txn| B[(stock_balances)]
    L -.rebuild / reconcile.-> B
    R[Reconciliation job] --> L
    R --> B
    R -->|drift metric| M[OTEL metrics]
```

### 7.3 Reservations
`inventory.stock_reservations` (mutable, concurrency token) holds allocations from Outbound/Quality holds. It feeds `quantity_reserved`. Reservations are not ledger movements (no stock has physically moved) until pick/ship confirm posts an issue.

---

## 8. Migrations, seeding, backup

### 8.1 Migration strategy
| Rule | Detail |
|---|---|
| EF Core migrations, **per module**, **per provider** | `dotnet ef migrations add` into the module's Infrastructure with a provider-specific migrations assembly |
| **Never auto-migrate on startup in prod** | Migrations run as an explicit, gated **deploy step** (`dotnet ef database update` / bundled migration executable) in the pipeline, with approval |
| **Must run from empty DB** | The full migration chain reconstructs the schema from nothing; verified in CI against a fresh Testcontainers Postgres each build |
| Forward-only in prod | No down-migrations run in prod; a bad migration is fixed by a new forward migration |
| Idempotent bundles | Use `--idempotent` SQL bundles so re-runs are safe |
| Zero-downtime shape | Expand/contract: add nullable→backfill→enforce across releases; never rename-in-place a hot column |

### 8.2 Seeding
- **Reference/system seed** (permission catalog, movement-type lookups, default roles) is applied idempotently after migrations, versioned, same in every environment.
- **Demo/dev seed** (sample org, items, warehouses) lives only in dev/test seeders, never runs in prod.
- Seeding is code (a seed runner), not manual SQL, so it is reviewable and repeatable.

### 8.3 Backup / restore
| Aspect | Approach |
|---|---|
| Backups | Managed Postgres automated daily full + continuous WAL (PITR). Retention per compliance (≥35 days PITR window baseline) |
| RPO / RTO | Target RPO ≤ 5 min (WAL), RTO ≤ 1 h; documented per environment |
| Restore drills | Quarterly restore-to-scratch drill; verified by running the reconciliation job (ledger vs balance) post-restore |
| Ledger integrity | Because the ledger is append-only and balances are rebuildable, a restore always yields a self-consistent state; rebuild balances after PITR |
| Encryption | At-rest encryption on storage; TLS in transit; backups encrypted |
| Export/WORM | Audit + old ledger partitions exported to immutable (WORM) storage before drop |

---

## 9. Concurrency token mapping quick-reference

| Table class | Postgres | SQL Server | API surface |
|---|---|---|---|
| Mutable aggregate (receipt, order, item, reservation) | `xmin` (`IsRowVersion`) | `row_version rowversion` | `ETag` / `If-Match` |
| Append-only (ledger, audit) | none | none | n/a (never updated) |
| Projection (stock_balances) | maintained in txn; optional `updated_at_utc` optimistic check | same | internal only |

---

## 10. Table ownership map (who owns what schema)

| Schema | Owning module | Key tables |
|---|---|---|
| `organizations` | Organizations | `organizations`, `organization_settings` |
| `identity` | IdentityAccess | `users`, `roles`, `permissions`, `user_role_assignments`, `user_scopes` |
| `warehouses` | Warehouses | `warehouses`, `zones`, `locations` |
| `catalog` | Catalog | `items`, `item_barcodes`, `units_of_measure`, `uom_conversions`, `categories` |
| `inventory` | Inventory | `stock_ledger_entries`, `stock_balances`, `stock_reservations`, `adjustments` |
| `inbound` | Inbound | `inbound_orders`, `receipts`, `receipt_lines` |
| `internal_ops` | InternalOperations | `putaway_tasks`, `move_tasks`, `count_tasks` |
| `outbound` | Outbound | `outbound_orders`, `pick_lists`, `shipments` |
| `returns` | Returns | `rmas`, `return_receipts` |
| `quality` | Quality | `quality_orders`, `inspections`, `holds` |
| `replenishment` | Replenishment | `replenishment_rules`, `suggestions` |
| `integrations` | Integrations | `outbox_messages`, `webhook_subscriptions`, `webhook_deliveries` |
| `notifications` | Notifications | `notifications`, `notification_deliveries` |
| `audit` | Audit | `audit_entries` (append-only, partitioned) |
| `reporting` | Reporting | read models / materialized views only |

`idempotency_keys` lives in a shared `platform` schema (used by `WarehousePlatform.Web`).
