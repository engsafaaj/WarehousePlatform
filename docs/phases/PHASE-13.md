# PHASE-13 — Full Client Platforms & Advanced Capabilities Backlog

> **This phase is a ROADMAP, not an implementation.** Nothing here is built during the prototype phases. It captures the future direction, rough sequencing, and dependencies for the full product beyond the PHASE-11 prototypes and the PHASE-12 pilot. Treat every item as **out of scope** until explicitly promoted into a real, scoped phase with its own 24-section plan.

## 1. Phase name
Full Client Platforms & Advanced Capabilities Backlog.

## 2. Goal
Provide a clear, sequenced, dependency-aware backlog for evolving WarehousePlatform from a piloted API + prototype clients into full operational client platforms and advanced warehouse capabilities — so future teams inherit direction, not a blank page. Explicitly mark all of it as out of scope for the prototype/pilot effort.

## 3. Why it comes in this order
It comes last because it depends on a stable, hardened, piloted platform (PHASES 10–12) and on lessons from the prototype clients (PHASE-11). Committing to full clients or advanced features before the pilot validates the core would be premature.

## 4. Prerequisites
PHASE-12 pilot completed with feedback; stable API contract; prototypes' learnings documented. Each backlog item requires its own discovery + 24-section phase plan before implementation.

## 5. In-scope (of the roadmap document only)
Documenting, sequencing, and stating dependencies for the backlog items below. **No code.**

## 6. Out-of-scope
Any implementation of the listed items during the current program. Each is a future project. This phase does not build, test, or deploy anything.

## 7. Affected modules
None now. Future items will touch clients and, where noted, add new server modules/capabilities (all via new scoped phases + ADRs).

## 8. Expected files/projects
Only `docs/ROADMAP.md` (this content, expanded) and future per-item phase files when promoted. No projects created now.

## 9. Domain rules
No new rules now. Any future item that changes inventory semantics must respect the immutable-ledger + rebuildable-balance invariants and go through an ADR.

## 10. Backlog items — roadmap with rough sequencing & dependencies
Grouped into waves; earlier waves unblock later ones.

**Wave A — Full first-party clients (depends on: piloted API, prototype learnings)**
1. **WPF full operational system** — complete back-office/admin operations UI (all modules), role-driven, bilingual. Dep: stable API + PHASE-11 WPF prototype.
2. **MAUI warehouse worker app** — full task-driven mobile ops (receive/putaway/pick/pack/count) with robust offline. Dep: prototype MAUI + Advanced offline sync (A4).
3. **Blazor admin portal** — full tenant/admin/reporting portal. Dep: prototype Blazor + reporting maturity.
4. **Advanced offline sync** — conflict resolution, durable queue, delta sync, idempotent replay at scale. Dep: MAUI prototype queue; server idempotency (PHASE-04). Unblocks A2.

**Wave B — Warehouse automation & data capture (depends on: Wave A clients)**
5. **Label designer** — user-defined label templates + print pipeline. Dep: inbound/outbound label hooks (05/07).
6. **RFID** — RFID read/write, tag-to-serial/lot mapping. Dep: serial/lot model (04), data-capture abstraction.
7. **Voice picking** — hands-free pick workflows. Dep: MAUI worker app (A2), picking (07).

**Wave C — Advanced operations (depends on: Waves A–B, mature ops data)**
8. **Wave / cluster / zone picking** — advanced picking strategies (explicitly deferred from PHASE-07). Dep: outbound (07), labor/worker app (A2).
9. **Yard management** — docks, trailers, appointments, gate. Dep: warehouse topology (03), inbound/outbound.
10. **Labor management** — task assignment, standards, productivity. Dep: task engine across ops phases.
11. **Slotting optimization** — data-driven location assignment. Dep: movement history (04), reporting (09).
12. **Robotics / automation integration** — AS/RS, AGV/AMR, conveyor. Dep: integrations (09), yard/labor.

**Wave D — External integrations & intelligence (depends on: integrations layer, data maturity)**
13. **Accounting integration** — financial posting/valuation export. Dep: outbox/integrations (09), valuation decisions.
14. **Purchasing / sales integration** — turn replenishment suggestions into real POs/SOs. Dep: replenishment suggestions (09), external ERP connectors.
15. **AI-assisted forecasting** — demand/replenishment forecasting. Dep: rich movement history (04/09), reporting.

**Wave E — Commercialization (depends on: everything stable + multi-tenant maturity)**
16. **Multi-company SaaS commercial edition** — hardened multi-tenant isolation (evaluate DB-per-tenant vs shared), billing, onboarding, SLAs. Dep: tenant scoping (02), hardening (10), deployment (12).

## 11. Database changes
None now. Future items (yard, labor, slotting, RFID mapping, forecasting stores, SaaS tenancy) will add schema via their own migrations and ADRs, preserving ledger invariants.

## 12. Security requirements
None now. Each future item inherits the SECURITY_MODEL and must pass OWASP API Top 10 review; SaaS edition (item 16) requires a dedicated tenant-isolation hardening review.

## 13. Logging & observability
None now. Future items extend OTel instrumentation; automation/robotics and forecasting need their own metrics and SLOs.

## 14. Test cases
None now. Each promoted item defines its own mandatory tests. Note carried forward: advanced picking (item 8) and offline sync (item 4) will need concurrency/idempotency tests as rigorous as PHASE-04's.

## 15. Performance considerations
None now. Flagged future hotspots: advanced picking optimization, slotting computation, forecasting jobs, RFID/robotics event throughput, SaaS scale — each needs its own load testing.

## 16. Migration considerations
None now. SaaS multi-tenancy (item 16) may require a tenancy-model migration (shared → hybrid/DB-per-tenant); must be planned as a major, rehearsed migration with backups.

## 17. Documentation updates
Maintain `docs/ROADMAP.md` as the living backlog; when an item is promoted, create its `PHASE-XX` file with all 24 sections and link it here. `CHANGELOG.md` records roadmap changes.

## 18. Risks
- **Backlog treated as commitment**. Mitigation: clearly marked out-of-scope; promotion requires a scoped phase + ADR.
- **Scope creep pulling backlog items into the pilot**. Mitigation: this document + gate reviews.
- **Dependencies ignored** (e.g., building advanced picking before the worker app). Mitigation: the wave sequencing + dependency notes here.
- **Tenancy-model regret** for SaaS. Mitigation: keep the shared-DB scoping clean now so a future model change is feasible.

## 19. Step-by-step implementation plan
There is no implementation this phase. Process for promoting a backlog item:
1. Pick an item consistent with wave sequencing and satisfied dependencies.
2. Run discovery for it; write a full 24-section `PHASE-XX` file and ADR(s).
3. Validate it does not violate core invariants (ledger immutability, tenant isolation, contract compatibility).
4. Schedule it; implement under the normal session/quality-gate process.
5. Update `docs/ROADMAP.md` and the brain files.

## 20. Measurable outputs
- A published, sequenced, dependency-annotated `docs/ROADMAP.md` covering all 16 items across waves A–E.
- Clear out-of-scope marking; a defined promotion process.

## 21. Quality Gate
- [ ] Roadmap lists all backlog items with wave sequencing and dependencies.
- [ ] Every item explicitly marked out of scope for the prototype/pilot program.
- [ ] Promotion process (item → scoped phase + ADR) documented.
- [ ] No implementation, schema, or endpoint introduced by this phase.

## 22. Definition of Done
A clear future roadmap exists: full client platforms and advanced capabilities are enumerated, sequenced into waves with dependencies, and unambiguously marked out of scope for the current program, with a defined process to promote any item into a real, fully-planned phase. (No build/test — documentation only.)

## 23. Rollback/recovery considerations
Pure documentation — rollback = git revert. No runtime/data impact. The roadmap itself is the recovery aid for future planning continuity.

## 24. Final checklist
- [ ] All 16 backlog items documented (full WPF, MAUI worker app, Blazor admin, advanced offline sync, label designer, RFID, voice picking, wave/cluster picking, yard, labor, slotting, robotics, accounting, purchasing/sales, AI forecasting, SaaS edition).
- [ ] Waves A–E with sequencing + dependencies.
- [ ] Out-of-scope clearly marked; promotion process defined.
- [ ] `docs/ROADMAP.md` published; CHANGELOG/brain updated.
