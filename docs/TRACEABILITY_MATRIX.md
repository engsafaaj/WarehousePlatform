# WarehousePlatform — Requirements Traceability Matrix

Status: PHASE-00 skeleton. Date: 2026-07-16. Owner: Principal Architect / QA.

Purpose: prove every requirement group is owned by a module, targeted to a phase, covered by planned test types, and tracked to done. Requirement IDs (`REQ-*`) are referenced **by group** here; exact per-line IDs live in `REQUIREMENTS.md` and are filled in as each phase elaborates them. Status values: **Planned → In Progress → Implemented → Verified → Done**. At PHASE-00 everything is **Planned**.

Test-type codes: **DU** Domain unit · **AU** Application unit · **INT** Integration · **DB** Database · **API** API functional · **CON** Contract · **ARCH** Architecture · **AUTHZ** Authorization · **TEN** Tenant isolation · **CONC** Concurrency · **IDEM** Idempotency · **MIG** Migration · **PERF** Performance · **LOAD** Load · **SEC** Security · **E2E** End-to-end · **SMOKE** Smoke.

---

## 1. Matrix

| REQ group | Owning module(s) | Target phase | Planned test types | Mandatory scenarios | Status |
|-----------|------------------|--------------|--------------------|--------------------|--------|
| Organizations (REQ-ORG-*) | Organizations, IdentityAccess | 02 | DU, AU, INT, API, AUTHZ, TEN, MIG | S14 | Planned |
| Warehouse Topology (REQ-WHT-*) | Warehouses | 03 | DU, INT, DB, API, TEN | S13 | Planned |
| Item Master (REQ-ITM-*) | Catalog | 03 | DU, AU, INT, DB, API, CON | — | Planned |
| UOM & Conversions (REQ-UOM-*) | Catalog | 03 | DU, AU, INT, API | S05 (math) | Planned |
| Stock Dimensions (lot/serial/expiry) (REQ-DIM-*) | Catalog, Inventory | 03/04 | DU, INT, DB, API | S04, S05 | Planned |
| Inventory Ledger (REQ-LED-*) | Inventory | 04 | DU, AU, INT, DB, CONC, IDEM, MIG, PERF | S01, S03, S09, S10, S18, S19 | Planned |
| Stock Balance projection (REQ-BAL-*) | Inventory | 04 | DU, INT, DB, CONC, PERF | S03, S18, S19 | Planned |
| Inbound / Receiving (REQ-INB-*) | Inbound | 05 | DU, AU, INT, API, IDEM | S01, S02, S15, S16 | Planned |
| Putaway (REQ-PUT-*) | Inbound, InternalOperations | 05 | DU, AU, INT, API | S08 | Planned |
| Internal Operations / Transfers (REQ-INT-*) | InternalOperations | 06 | DU, INT, API, CONC | S08, S09 | Planned |
| Removal Strategies (FEFO/FIFO/etc.) (REQ-REM-*) | Inventory, Outbound | 07 | DU, AU, INT | S05 | Planned |
| Outbound / Orders (REQ-OUT-*) | Outbound | 07 | DU, AU, INT, API, CONC, IDEM | S03, S06, S07, S15, S16 | Planned |
| Advanced Picking (REQ-PCK-*) | Outbound | 07 (basic) / BACKLOG (wave/zone) | DU, AU, INT, API | S05 | Planned |
| Packing / Shipping (REQ-SHP-*) | Outbound | 07 | DU, INT, API | S06, S07 | Planned |
| Returns (REQ-RET-*) | Returns | 08 | DU, AU, INT, API | — | Planned |
| Counting / Cycle Count (REQ-CNT-*) | InternalOperations, Inventory | 08 | DU, AU, INT, API | S11, S12 | Planned |
| Traceability (REQ-TRC-*) | Quality, Inventory, Audit | 08 | DU, INT, API | S04, S05 | Planned |
| Quality / Quarantine (REQ-QUA-*) | Quality | 08 | DU, AU, INT, API | S06, S07 | Planned |
| Replenishment (REQ-RPL-*) | Replenishment | 09 | DU, AU, INT, API | — | Planned |
| Valuation (basic) (REQ-VAL-*) | Inventory, Reporting | 09 (basic) / BACKLOG (FIFO/landed) | DU, AU, INT | — | Planned |
| Approvals (REQ-APR-*) | InternalOperations, Quality | 08/09 | DU, AU, INT, API | S12 | Planned |
| Notifications (REQ-NTF-*) | Notifications | 09 | AU, INT | S17 | Planned |
| Reporting (REQ-RPT-*) | Reporting | 09 | AU, INT, API, PERF | S18, S19 | Planned |
| Integrations / Import-Export / Webhooks (REQ-ING-*) | Integrations | 09 | AU, INT, API, IDEM | S17, S20 | Planned |
| API (versioning, ProblemDetails, pagination) (REQ-API-*) | all (Web host) | 01→10 | API, CON, SMOKE | — | Planned |
| Security (authn/authz/tenant/audit) (REQ-SEC-*) | IdentityAccess, Audit | 02, hardened 10 | AUTHZ, TEN, SEC, INT | S13, S14 | Planned |
| NFR (perf, availability, backup, obs) (REQ-NFR-*) | cross-cutting / Ops | 10, 12 | PERF, LOAD, SMOKE, SEC | S18, S19 | Planned |

---

## 2. Reverse index — mandatory scenario → REQ groups / phase

| Scenario | REQ groups touched | Phase |
|----------|--------------------|-------|
| S01, S02 (receipt idempotency/dup) | INB, LED | 04/05 |
| S03 (reserve last qty) | BAL, OUT | 04/07 |
| S04 (same serial) | DIM, TRC | 04/08 |
| S05 (FEFO) | UOM, REM, PCK | 07 |
| S06, S07 (expired/quarantine block) | QUA, OUT, SHP | 07/08 |
| S08 (partial transfer) | PUT, INT | 06 |
| S09 (mid-post failure) | LED, INT | 04/06 |
| S10 (reversal) | LED | 04 |
| S11, S12 (blind count / variance) | CNT, APR | 08 |
| S13, S14 (isolation) | WHT, ORG, SEC | 02/03 |
| S15, S16 (mobile drop / resubmit) | INB, OUT | 05/07 |
| S17 (webhook retry) | ING, NTF | 09 |
| S18 (rebuild) | LED, BAL, RPT | 04 |
| S19 (reconcile) | LED, BAL, NFR | 04 |
| S20 (import valid+invalid) | ING | 09 |

---

## 3. How to keep this matrix updated (per phase)

1. **Start of phase:** expand the phase's REQ group(s) into concrete `REQ-*` IDs in REQUIREMENTS.md; add/replace the grouped rows here with per-ID rows for the active module.
2. **During phase:** as each test is written, flip the relevant row's status Planned→In Progress→Implemented, and record the test class/method (or `Trait`) so the link is navigable.
3. **At the gate:** a requirement moves to **Verified** only when its planned test types are green in CI; **Done** when it also meets phase DoD (QUALITY_GATES.md §4).
4. **Deferrals:** if a requirement is pushed to a later phase or BACKLOG, keep the row, set status to Planned, and point the phase column at the new target — never delete the row (traceability must show gaps, not hide them).
5. **Audit:** the gate check "outputs matched to phase requirements" reads this matrix; any Planned row whose phase equals the just-finished phase is a gate failure unless explicitly deferred with a BACKLOG link.
