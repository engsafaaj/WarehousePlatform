# PHASE-00 — Discovery, Research & Project Brain

**Status: IN PROGRESS (this session)**

## 1. Phase name
Discovery, Research & Project Brain.

## 2. Goal
Establish the complete non-code foundation of WarehousePlatform: the "project brain" (persistent memory), research and competitor analysis, requirements and scope, pinned stack and architecture decisions, risk register, assumptions, the 14-phase roadmap, and the reusable session/review prompts. At the end of this phase any agent or engineer can open the repo, read the memory files, and continue coherently. **No business functionality is produced.**

## 3. Why it comes in this order
Everything downstream depends on a fixed, written set of decisions. Building code before the stack, module boundaries, ledger model, tenancy model, and quality gates are pinned guarantees rework and contradictory choices across a bilingual, multi-session, multi-agent effort. The brain also makes the work resumable: sessions are short and agents change, so durable memory (STATE/BRAIN/HANDOFF) is a prerequisite, not a nicety.

## 4. Prerequisites
- Git repository initialized (done: `.gitattributes`, `.gitignore` committed).
- Confirmed toolchain availability locally: .NET SDK 10.0.301, Docker for Testcontainers/Aspire, PostgreSQL 18 image.
- Stakeholder input on domain scope (warehouse/inventory), target clients (WPF/MAUI/Blazor), and the bilingual (AR/EN) requirement.

## 5. In-scope
- `docs/phases/PHASE-00.md … PHASE-13.md` (this roadmap).
- `docs/prompts/` — the 6 reusable prompts (session start/end, phase execution, code review, security review, bug fix).
- Project brain scaffolding: `AGENTS.md`, `.agent/BRAIN.md`, `.agent/STATE.yaml`, `.agent/CURRENT_PHASE.md`, `.agent/NEXT_ACTIONS.md`, `.agent/HANDOFF.md`.
- `docs/adr/` — initial Architecture Decision Records (stack, modular monolith, tenancy, ledger, tenancy scoping, API versioning, error model, concurrency/idempotency).
- Supporting docs: `docs/REQUIREMENTS.md`, `docs/SCOPE.md`, `docs/COMPETITOR_ANALYSIS.md`, `docs/ARCHITECTURE.md`, `docs/SECURITY_MODEL.md`, `docs/RISKS.md`, `docs/ASSUMPTIONS.md`, `docs/GLOSSARY.md`, `CHANGELOG.md`, `KNOWN_ISSUES.md`.

## 6. Out-of-scope
- Any C# project, solution file, package reference, or migration.
- Any endpoint, database table, or test.
- Final UI/UX designs; commercial/SaaS packaging; client app code.

## 7. Affected modules
None (no code). Conceptually the brain defines all 15 modules: IdentityAccess, Organizations, Warehouses, Catalog, Inventory, Inbound, InternalOperations, Outbound, Returns, Quality, Replenishment, Reporting, Integrations, Notifications, Audit.

## 8. Expected files/projects
No projects. Files: the phase docs, prompt files, ADRs, brain/memory files, and supporting docs listed in section 5. Directory layout:
```
docs/
  phases/PHASE-00..13.md
  prompts/{SESSION_START_PROMPT,SESSION_END_CHECKLIST,PHASE_EXECUTION_PROMPT,CODE_REVIEW_PROMPT,SECURITY_REVIEW_PROMPT,BUG_FIX_PROMPT}.md
  adr/ADR-0001..NNNN.md
  {REQUIREMENTS,SCOPE,COMPETITOR_ANALYSIS,ARCHITECTURE,SECURITY_MODEL,RISKS,ASSUMPTIONS,GLOSSARY}.md
AGENTS.md
CHANGELOG.md
KNOWN_ISSUES.md
.agent/{BRAIN.md,STATE.yaml,CURRENT_PHASE.md,NEXT_ACTIONS.md,HANDOFF.md}
```

## 9. Domain rules
Documented as pinned decisions (not code): immutable Inventory Ledger + rebuildable Stock Balance projection; `decimal` qty `numeric(18,4)` / cost `numeric(18,6)`; UTC storage; multi-tenant via shared DB + `OrganizationId` scoping; URL versioning `/api/v1`; Problem Details RFC 9457; Idempotency keys on sensitive ops; optimistic concurrency (row version + ETag); domain events in-module, Outbox for external; Domain never references EF Core/ASP.NET.

## 10. Expected API endpoints
None. (API surface is only enumerated as future intent inside later phase files.)

## 11. Database changes
None.

## 12. Security requirements
Document the security model only: external OIDC + JWT resource server (Keycloak dev; OpenIddict if self-issuing; no Duende), object- and function-level authorization, tenant/warehouse scoping, token storage rules per client, audit foundation, no secrets in repo. See `docs/SECURITY_MODEL.md` and `docs/prompts/SECURITY_REVIEW_PROMPT.md`.

## 13. Logging & observability
Document the intended stack: OpenTelemetry 1.16 (traces/metrics/logs), correlation ids, structured logging, no sensitive data in logs. No wiring this phase.

## 14. Test cases
No automated tests (no code). "Tests" here are consistency checks (see Quality Gate): every phase file has 24 sections; the roadmap has no gaps/contradictions; memory files agree; the pinned stack in BRAIN matches every phase file.

## 15. Performance considerations
None runtime. Documentation only: capture performance targets as future acceptance criteria inside PHASE-04 (ledger) and PHASE-10 (hardening) so they are not invented later.

## 16. Migration considerations
None (no schema). Record the migration strategy as a decision (EF Core migrations, controlled deploy step, empty-DB rehearsal) for later phases.

## 17. Documentation updates
This phase *is* documentation. Ensure `CHANGELOG.md` records the brain creation and `README` (if present) links to `docs/`.

## 18. Risks
- **Analysis paralysis** — over-planning delays code. Mitigation: fixed 24-section template, time-boxed.
- **Brain drift** — memory files diverge from reality once code starts. Mitigation: SESSION_END_CHECKLIST mandates brain updates every session.
- **Contradictory decisions** across docs. Mitigation: single source of truth in BRAIN.md; ADRs are authoritative.
- **Bilingual inconsistency** — AR/EN docs diverge. Mitigation: phase docs English; only session prompt files Arabic, with fixed content.

## 19. Step-by-step implementation plan (what was actually produced this session)
1. Wrote the two fixed Arabic session prompts: `SESSION_START_PROMPT.md`, `SESSION_END_CHECKLIST.md`.
2. Wrote the four English/bilingual reusable prompts: `PHASE_EXECUTION_PROMPT.md`, `CODE_REVIEW_PROMPT.md`, `SECURITY_REVIEW_PROMPT.md`, `BUG_FIX_PROMPT.md`.
3. Wrote all 14 phase files `PHASE-00.md … PHASE-13.md` under `docs/phases/`, each with the mandated 24 sections and phase-specific detail (PHASE-04 the longest and most rigorous).
4. (Follow-on within this phase) populate `.agent/` brain files, `AGENTS.md`, ADRs, and the supporting `docs/*.md` so the brain is complete and self-consistent.
5. Cross-check every phase file against the pinned stack and architecture; reconcile any contradiction.
6. Update `CHANGELOG.md` and `.agent/STATE.yaml` to mark PHASE-00 progress and set PHASE-01 as next.

## 20. Measurable outputs
- 14 phase files present, each containing all 24 numbered sections.
- 6 prompt files present; the 2 Arabic files match the specified content exactly.
- Brain files present and mutually consistent (BRAIN ↔ STATE ↔ CURRENT_PHASE ↔ NEXT_ACTIONS ↔ HANDOFF).
- ADR set covers stack, architecture, tenancy, ledger, versioning, error model, concurrency/idempotency.

## 21. Quality Gate
- [ ] Every phase file has 24 sections, no placeholders-only sections.
- [ ] Roadmap ordering is coherent (each phase's prerequisites are satisfied by earlier phases).
- [ ] Pinned stack/architecture identical across all files (no upgrade recommendations, no forbidden tech: no Duende, no NetArchTest).
- [ ] Arabic prompt files are byte-faithful to the spec.
- [ ] Brain files consistent; no contradiction between them.

## 22. Definition of Done
The full project brain exists and is internally consistent: phases, prompts, ADRs, memory files, and supporting docs are written and agree with each other. **Build/test = N/A (no code yet).** PHASE-01 can start solely from the written brain.

## 23. Rollback/recovery considerations
Pure docs — rollback is `git revert`/restore of the docs commit. No runtime, data, or migration to undo. Recovery of the brain after loss = restore from git history; the brain is the recovery mechanism for later phases.

## 24. Final checklist
- [ ] 14 phase files written.
- [ ] 6 prompt files written (2 Arabic verbatim, 4 English/bilingual).
- [ ] `.agent/` brain files created and consistent.
- [ ] ADRs created for all pinned decisions.
- [ ] Supporting `docs/*.md` created.
- [ ] `CHANGELOG.md` + `KNOWN_ISSUES.md` initialized.
- [ ] STATE marks PHASE-00 progress, PHASE-01 next.
