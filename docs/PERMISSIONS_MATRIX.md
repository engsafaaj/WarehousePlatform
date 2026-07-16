# WarehousePlatform — Permissions Matrix

> Status: Baseline · Last updated: 2026-07-16 · Owner: IdentityAccess
> Permissions are granular `resource.verb` strings. Roles are **bundles** of permissions. **Organization + Warehouse scope apply on top of every role** (see SECURITY_MODEL §2).

---

## 1. Permission model

- Format: `<module>.<resource>.<verb>` — e.g. `inbound.receipt.post`.
- **Verb separation is deliberate**: `view` / `create` / `update` / `approve` / `post` / `reverse` are distinct permissions so Separation of Duties can be enforced.
- A role grants a set; the effective set is `roles ⋂ (org scope) ⋂ (warehouse scope)`.
- **Scope legend used in the big matrix:**

| Symbol | Meaning |
|---|---|
| ● | Allowed (within the user's org) |
| ◐ | Allowed but **warehouse-scoped** (only assigned warehouses) |
| ○ | Allowed **org-wide** (all warehouses in the org) |
| — | Denied |
| ⊘ | Denied by **Separation of Duties** even though role is otherwise adjacent |

Platform Administrator is **cross-org** (platform scope); all others are **within a single organization**.

---

## 2. Granular permission catalog

### Administration & Identity
| Permission | Meaning |
|---|---|
| `admin.org.manage` | create/suspend organizations (platform) |
| `admin.org.settings` | edit org settings (tz, currency, formats) |
| `admin.user.manage` | invite/deactivate users, assign roles |
| `admin.role.manage` | create roles, assign permissions |
| `admin.scope.assign` | assign org/warehouse scope to users |
| `admin.warehouse.manage` | create/edit warehouses, zones, locations |

### Catalog
| `catalog.item.read` · `catalog.item.create` · `catalog.item.update` · `catalog.item.deactivate` · `catalog.barcode.manage` · `catalog.uom.manage` · `catalog.item.import` |

### Inventory
| `inventory.balance.read` · `inventory.ledger.read` · `inventory.adjustment.create` · `inventory.adjustment.approve` · `inventory.adjustment.post` · `inventory.adjustment.reverse` · `inventory.transfer.create` · `inventory.transfer.post` · `inventory.reservation.manage` · `inventory.status.change` |

### Inbound
| `inbound.order.read` · `inbound.order.manage` · `inbound.receipt.create` · `inbound.receipt.post` · `inbound.receipt.reverse` · `inbound.discrepancy.manage` |

### Internal Operations
| `ops.putaway.execute` · `ops.move.create` · `ops.move.execute` · `ops.count.create` · `ops.count.approve` · `ops.count.post` |

### Outbound
| `outbound.order.read` · `outbound.order.manage` · `outbound.allocate` · `outbound.pick.create` · `outbound.pick.confirm` · `outbound.pack.confirm` · `outbound.ship.confirm` · `outbound.ship.reverse` |

### Returns
| `returns.rma.manage` · `returns.receipt.create` · `returns.disposition.decide` · `returns.receipt.post` |

### Quality
| `quality.order.read` · `quality.order.manage` · `quality.inspection.execute` · `quality.disposition.decide` · `quality.hold.manage` |

### Replenishment
| `replenishment.rule.manage` · `replenishment.suggestion.read` · `replenishment.suggestion.approve` |

### Reporting / Integration / Audit / Notifications
| `report.read` · `report.export` · `integration.webhook.manage` · `integration.client.manage` · `integration.event.replay` · `audit.log.read` · `notification.manage` |

---

## 3. Role → permission-group matrix

Columns are permission **groups**; cells use the scope legend from §1.
Roles: PA=Platform Admin, OA=Org Admin, WM=Warehouse Manager, RO=Receiving Officer, PO=Putaway Operator, PK=Picker, PC=Packer, DP=Dispatcher, IC=Inventory Controller, QO=Quality Officer, AP=Approver, AU=Auditor, RU=Read-Only, IU=Integration Client.

| Permission group | PA | OA | WM | RO | PO | PK | PC | DP | IC | QO | AP | AU | RU | IU |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| **admin.org.manage** (platform) | ● | — | — | — | — | — | — | — | — | — | — | — | — | — |
| **admin.org.settings** | ● | ○ | — | — | — | — | — | — | — | — | — | — | — | — |
| **admin.user / role / scope** | ● | ○ | — | — | — | — | — | — | — | — | — | — | — | — |
| **admin.warehouse.manage** | ● | ○ | ◐ | — | — | — | — | — | — | — | — | — | — | — |
| **catalog.read** | ● | ○ | ◐ | ◐ | ◐ | ◐ | ◐ | ◐ | ○ | ◐ | ◐ | ○ | ○ | ○ |
| **catalog.create/update/deactivate** | ● | ○ | ◐ | — | — | — | — | — | ○ | — | — | — | — | ● (via client) |
| **catalog.import** | ● | ○ | ◐ | — | — | — | — | — | ○ | — | — | — | — | ● |
| **inventory.balance.read** | ● | ○ | ◐ | ◐ | ◐ | ◐ | ◐ | ◐ | ○ | ◐ | ◐ | ○ | ○ | ○ |
| **inventory.ledger.read** | ● | ○ | ◐ | — | — | — | — | — | ○ | ◐ | ◐ | ○ | ◐ | ○ |
| **inventory.adjustment.create** | ● | ○ | ◐ | ⊘ | — | — | — | — | ◐ | — | — | — | — | — |
| **inventory.adjustment.approve** | ● | ○ | ◐ | — | — | — | — | — | ⊘ | — | ◐ | — | — | — |
| **inventory.adjustment.post** | ● | ○ | ◐ | ⊘ | — | — | — | — | ◐ | — | — | — | — | — |
| **inventory.adjustment.reverse** | ● | ○ | ◐ | — | — | — | — | — | ◐ | — | — | — | — | — |
| **inventory.transfer.create/post** | ● | ○ | ◐ | — | ◐ | — | — | — | ◐ | — | — | — | — | — |
| **inventory.status.change** | ● | ○ | ◐ | — | — | — | — | — | ◐ | ◐ | — | — | — | — |
| **inbound.order.read/manage** | ● | ○ | ◐ | ◐ | — | — | — | — | ◐ | — | — | ○ | ◐ | ● |
| **inbound.receipt.create** | ● | ○ | ◐ | ◐ | — | — | — | — | — | — | — | — | — | ● |
| **inbound.receipt.post** | ● | ○ | ◐ | ◐ | — | — | — | — | ◐ | — | — | — | — | — |
| **inbound.receipt.reverse** | ● | ○ | ◐ | ⊘ | — | — | — | — | ◐ | — | — | — | — | — |
| **ops.putaway.execute** | ● | ○ | ◐ | — | ◐ | — | — | — | ◐ | — | — | — | — | — |
| **ops.move.create/execute** | ● | ○ | ◐ | — | ◐ | — | — | — | ◐ | — | — | — | — | — |
| **ops.count.create** | ● | ○ | ◐ | — | ◐ | — | — | — | ◐ | — | — | — | — | — |
| **ops.count.approve** | ● | ○ | ◐ | — | — | — | — | — | ⊘ | — | ◐ | — | — | — |
| **ops.count.post** | ● | ○ | ◐ | — | — | — | — | — | ◐ | — | — | — | — | — |
| **outbound.order.read/manage** | ● | ○ | ◐ | — | — | ◐ | ◐ | ◐ | ◐ | — | — | ○ | ◐ | ● |
| **outbound.allocate** | ● | ○ | ◐ | — | — | — | — | ◐ | ◐ | — | — | — | — | ● |
| **outbound.pick.create** | ● | ○ | ◐ | — | — | ◐ | — | ◐ | — | — | — | — | — | — |
| **outbound.pick.confirm** | ● | ○ | ◐ | — | — | ◐ | — | — | — | — | — | — | — | — |
| **outbound.pack.confirm** | ● | ○ | ◐ | — | — | — | ◐ | — | — | — | — | — | — | — |
| **outbound.ship.confirm** | ● | ○ | ◐ | — | — | — | — | ◐ | — | — | — | — | — | — |
| **outbound.ship.reverse** | ● | ○ | ◐ | — | — | — | — | ⊘ | ◐ | — | — | — | — | — |
| **returns.rma.manage** | ● | ○ | ◐ | ◐ | — | — | — | — | ◐ | — | — | — | — | ● |
| **returns.receipt.create/post** | ● | ○ | ◐ | ◐ | — | — | — | — | ◐ | — | — | — | — | — |
| **returns.disposition.decide** | ● | ○ | ◐ | — | — | — | — | — | ◐ | ◐ | — | — | — | — |
| **quality.order.read/manage** | ● | ○ | ◐ | — | — | — | — | — | ◐ | ◐ | — | ○ | ◐ | — |
| **quality.inspection.execute** | ● | ○ | ◐ | — | — | — | — | — | — | ◐ | — | — | — | — |
| **quality.disposition.decide** | ● | ○ | ◐ | — | — | — | — | — | — | ◐ | — | — | — | — |
| **quality.hold.manage** | ● | ○ | ◐ | — | — | — | — | — | ◐ | ◐ | — | — | — | — |
| **replenishment.rule.manage** | ● | ○ | ◐ | — | — | — | — | — | ◐ | — | — | — | — | — |
| **replenishment.suggestion.read** | ● | ○ | ◐ | — | — | — | — | — | ◐ | — | — | ○ | ◐ | ● |
| **replenishment.suggestion.approve** | ● | ○ | ◐ | — | — | — | — | — | ⊘ | — | ◐ | — | — | — |
| **report.read** | ● | ○ | ◐ | ◐ | ◐ | ◐ | ◐ | ◐ | ○ | ◐ | ◐ | ○ | ○ | ○ |
| **report.export** | ● | ○ | ◐ | — | — | — | — | — | ○ | ◐ | — | ○ | — | ● |
| **integration.webhook.manage** | ● | ○ | — | — | — | — | — | — | — | — | — | — | — | ● |
| **integration.client.manage** | ● | ○ | — | — | — | — | — | — | — | — | — | — | — | — |
| **integration.event.replay** | ● | ○ | — | — | — | — | — | — | — | — | — | — | — | ● |
| **audit.log.read** | ● | ○ | — | — | — | — | — | — | — | — | — | ○ | — | — |
| **notification.manage** | ● | ○ | ◐ | — | — | — | — | — | — | — | — | — | — | — |

---

## 4. Separation-of-Duties rules (the ⊘ cells, explained)

| Rule | Enforced |
|---|---|
| **Receiving Officer cannot post inventory adjustments** (`inventory.adjustment.create/post`) | RO receives; adjustments belong to Inventory Controller. Prevents "receive short, quietly adjust". |
| **Receiving Officer cannot reverse own receipts** | Reversal needs WM/IC — dual control on posted stock. |
| **Inventory Controller cannot approve their own adjustment/count/suggestion** | `approve` sits with Approver/WM. Creator ≠ approver, enforced at runtime by `createdBy != currentUser` even if a user holds both permissions. |
| **Dispatcher cannot reverse own shipment** | Ship reversal (post-issue) requires IC/WM. |
| **Approver cannot approve an operation they created** | Runtime check: `APPROVAL_SELF_NOT_ALLOWED` (403) regardless of role bundle. |

These are enforced **at runtime**, not just by omission from the matrix — a user assigned both `create` and `approve` (small orgs) is still blocked from self-approval on the same document.

---

## 5. Role summaries

| Role | Intent |
|---|---|
| **Platform Administrator** | Cross-org platform operator; manages orgs and platform config. Not an org data user. |
| **Organization Administrator** | Full control **within one org**, org-wide (○) scope; manages users, roles, warehouses, settings. |
| **Warehouse Manager** | Runs one or more assigned warehouses (◐); can do most operational + approval actions in scope. |
| **Receiving Officer** | Inbound: create/post receipts, manage discrepancies. No adjustments (SoD). |
| **Putaway Operator** | Executes putaway/moves/counts in assigned warehouses. No posting authority beyond task execution. |
| **Picker** | Creates/confirms picks in scope. |
| **Packer** | Confirms packing. |
| **Dispatcher** | Allocates + confirms shipments; cannot reverse own shipment. |
| **Inventory Controller** | Owns ledger/balances integrity: adjustments, transfers, counts posting, quality/return dispositions. Cannot self-approve. |
| **Quality Officer** | Inspections, holds, dispositions, status changes for quality. |
| **Approver** | Approves adjustments/counts/replenishment; never approves own work. |
| **Auditor** | Org-wide **read** incl. ledger + audit log. No writes anywhere. |
| **Read-Only User** | Read balances/orders/reports in scope. No ledger/audit. |
| **Integration Client** | Machine account (Client Credentials): order intake, catalog sync, webhooks, event replay, exports. No interactive/admin authority. |

---

## 6. Scoping reminder

Role permissions are the **ceiling**; org + warehouse scope is the **filter**. A Warehouse Manager with `inventory.adjustment.post` (●/◐) can only post for warehouses assigned via `admin.scope.assign`. Any request naming an out-of-scope org/warehouse → `TENANT_SCOPE_VIOLATION` (SECURITY_MODEL §2). Scope is resolved from token claims + IdentityAccess assignments, never from the request body.
