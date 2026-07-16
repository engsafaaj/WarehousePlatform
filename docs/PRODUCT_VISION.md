# Product Vision — WarehousePlatform

> Baseline v1.0 — 2026-07-16. Companion to `PROJECT_CHARTER.md`. Tiers defined in `SCOPE_MATRIX.md`; terms in `DOMAIN_GLOSSARY_AR_EN.md`.

---

## 1. Vision Statement

**A warehouse's stock truth should be as trustworthy as a bank ledger.** WarehousePlatform makes physical inventory an immutable, append-only ledger with a reconcilable balance projection, exposed through a clean, versioned, API-first contract. It runs standalone for one organization today and grows into a multi-tenant SaaS tomorrow — without a rewrite, without the client apps ever knowing an inventory rule.

## 2. Target Users

| Segment | Who they are | What they need from us |
|---------|--------------|------------------------|
| SMB warehouse | 1 site, a few operators, spreadsheets today | Fast onboarding, correct stock, no config maze |
| Growing distributor | 2–5 warehouses, lots/expiry matter | FEFO removal, traceability, cycle counts, receiving discipline |
| 3PL / multi-owner | Holds stock for others (owner dimension) | Owner-scoped balances, clean audit, isolation |
| Regulated goods | Pharma/food, recall obligations | Lot/serial traceability, quarantine, recall, expiry control |
| Enterprise (later) | Many sites, integrations, SaaS | Multi-tenant, advanced picking/valuation as optional modules |

**Operator personas:** Receiver, Putaway operator, Picker, Packer, Shipper, Counter, Quality inspector, Warehouse supervisor (approvals), Administrator (topology, users, permissions).

## 3. Positioning — "Standalone now, SaaS-evolvable"

WarehousePlatform is architected so the **same codebase** serves both deployment shapes:

| Dimension | Standalone (v1 day one) | Multi-tenant SaaS (evolution) |
|-----------|-------------------------|-------------------------------|
| Tenancy | One `OrganizationId`, still enforced | Many orgs, shared DB + scoping |
| Boundaries | Explicit + test-enforced already | Same tests, now load-bearing |
| Migrations | Additive from empty DB | Additive only — no rewrite |
| Identity | External OIDC (Keycloak dev) | Same protocol, per-tenant realms/claims |
| Billing/commercial edition | Not present | Future, optional, out of v1 |

The multi-tenant seams exist from the first migration; SaaS is a **configuration and hardening milestone**, not an architectural pivot.

## 4. Differentiators

| Differentiator | Why it matters | How we deliver it |
|----------------|----------------|-------------------|
| Reliable ledger | Stock disputes end at the ledger | Immutable, append-only `InventoryLedgerEntry` |
| Reconcilable balances | Trust the number, and prove it | `StockBalance` is a rebuildable projection; reconcile job = 0 variance |
| Full traceability | Recalls, audits, expiry | Forward/backward trace on lot/serial; correlation IDs |
| Precise permissions | Least privilege on real actions | Permission model on posting/reversal/override actions |
| Clean API-first | Any client, no rule drift | API owns all rules; clients are thin; contract tests |
| Bilingual RTL/LTR | Real operators, real language | Canonical AR/EN glossary; clients localize at the edge |
| Correctness invariants | No silent data loss | No negative stock, immutable postings, reversal-only corrections |

## 5. Non-Goals for v1

- Not an ERP: no GL/accounting, no purchasing, no sales/CRM, no manufacturing/BOM execution.
- Not an optimization engine: no wave/cluster/route/slotting algorithms, no labor management.
- Not hardware middleware: no RFID, voice, robotics/AS-RS, yard/dock scheduling.
- Not a commercial SaaS product yet: no billing, no self-serve tenant signup, no marketplace.
- Not multi-valuation: only weighted-average (WA) valuation in v1.

These are **deferred, not rejected** — most map to Advanced/Future tiers in `SCOPE_MATRIX.md`.

## 6. Product Principles (distilled from competitor analysis)

| Principle | Learned from | Our stance |
|-----------|-------------|------------|
| Flexibility without config sprawl | Odoo | Configurable topology/UOM/rules, but sane defaults; a simple warehouse needs near-zero setup |
| Clarity over density | Zoho Inventory | Few concepts, named consistently AR/EN; obvious happy paths |
| Worker-app precision | Dynamics 365 SCM warehouse app | Task-driven operator flows (putaway/pick/count) with exact scans and confirmations |
| Advanced power stays optional | SAP EWM / Oracle WMS | Wave/slotting/valuation-beyond-WA exist only as opt-in modules; never block the simple case |
| Ledger discipline | Accounting systems | Post + reverse, never edit; balance is a projection, not a hand-maintained number |
| API is the product | Modern platform playbooks | Contract-first, versioned, idempotent, observable |

## 7. What Success Looks Like (narrative)

A new distributor installs WarehousePlatform for a single warehouse on Monday. By Tuesday they have defined their site, one warehouse, a handful of zones and bins, and imported items with UOMs and barcodes. Wednesday they receive their first purchase delivery against an expected receipt: the receiver scans, quantities post to the ledger, putaway tasks route stock to bins, and the balance updates itself — nobody typed a stock number. Thursday a picker fulfills an issue order; stock is reserved then allocated then issued, each step a ledger entry, on-hand never goes negative. Friday a supervisor runs a cycle count on one zone; a small variance posts as an **adjustment**, fully attributed to a user with a reason. Six months later a supplier reports a bad lot: the owner runs a **backward trace** to the receipt and a **forward trace** to every shipment that touched it, quarantines what remains, and issues a recall — in minutes. A year later the business opens a second site and, eventually, offers the platform to a partner as a second tenant. Nothing is rewritten; a boundary that was always tested simply starts carrying real weight.

**Success is:** the stock number is never argued about, because it can always be rebuilt and explained.

## 8. Capability Tier Overview

| Domain | Core | Standard | Advanced | Future | Out-of-scope (v1) |
|--------|:----:|:--------:|:--------:|:------:|:-----------------:|
| Org/entity/site topology | ✔ | | | | |
| Warehouse → bin topology | ✔ | | | | |
| Items/variants/barcodes | ✔ | | | | |
| UOM + conversions + packaging | ✔ | | | | |
| Stock dimensions (lot/serial/status/owner/expiry/LP) | ✔ | | | | |
| Immutable ledger + balance projection | ✔ | | | | |
| Inbound/receiving + putaway | ✔ | | | | |
| Internal transfers/moves/adjustments | ✔ | | | | |
| Removal strategies (FIFO/FEFO) | ✔ | | | | |
| Outbound/issue + basic picking | ✔ | | | | |
| Packing/shipping | | ✔ | | | |
| Returns | | ✔ | | | |
| Cycle/full counting | | ✔ | | | |
| Quality/quarantine/disposition | | ✔ | | | |
| Traceability + recall | | ✔ | | | |
| Replenishment (reorder point/safety stock) | | ✔ | | | |
| Approvals/workflow | | ✔ | | | |
| Notifications | | ✔ | | | |
| Reporting/KPIs | | ✔ | | | |
| Valuation — WA | | ✔ | | | |
| Wave/cluster/zone picking | | | ✔ | | |
| Slotting optimization | | | ✔ | | |
| Labor management | | | | ✔ | |
| Route optimization | | | | ✔ | |
| RFID | | | | | ✔ |
| Voice picking | | | | | ✔ |
| Robotics/AS-RS, yard mgmt | | | | | ✔ |
| Valuation beyond WA (FIFO/LIFO/standard) | | | | ✔ | |
| Full accounting/purchasing/sales | | | | | ✔ |
| Commercial multi-company SaaS edition | | | | ✔ | |

✔ marks the tier at which the domain first ships. Detailed rationale and REQ cross-references live in `SCOPE_MATRIX.md`.
