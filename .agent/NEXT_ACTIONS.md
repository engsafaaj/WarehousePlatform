# Next Actions

## Live pilot is up — hardening follow-ups (only on explicit instruction)
The app is deployed and functional at http://warehousepro.runasp.net (see HANDOFF for how to use/redeploy).
Before treating it as more than a pilot:
- **TLS at the edge** (URL is `http://` today).
- **Return to external OIDC for GA** (ADR-0003): stand up an IdP, drop `Jwt:SigningKey`, set `Jwt:Authority`; the pilot `/auth/token` + shared credential then disappear. Replace the client username/password login with OIDC.
- **Rotate** the signing key + pilot password; move prod secrets to the host's secret store (not `appsettings.Production.json`).
- **Least-privilege DB role**; backup/restore + rollback drills on the live DB.
- Run the client device heads (Android/iOS/Mac) on their toolchains; live E2E smoke in CI.
- Integration tests locally: use `-parallel none` on memory-constrained machines.

## All planned phases (00–13) are complete
**All planned phases (00–13) are complete.** There is no further phase to execute. This file now tracks
(1) the infra-gated close-out of PHASE-11/12 and (2) the process for promoting roadmap items. Do nothing
below without an explicit instruction.

## No further phase
The program plan (PHASE-00 … PHASE-13) is done. New work happens only by **promoting a [docs/ROADMAP.md](../docs/ROADMAP.md)
backlog item** into its own scoped phase (24-section `docs/phases/PHASE-XX.md` + ADR(s)), following the
promotion process in ROADMAP.md and the one-phase-per-session + Quality-Gate discipline.

## Infra-gated close-out (needs real infrastructure, not this headless box)
### PHASE-12 (deployment)
1. Container: build + push `deploy/Dockerfile.api`; Trivy scan (fail CRITICAL/HIGH) + CycloneDX SBOM (`release.yml`).
2. SQL Server: apply the migration set to an **empty** DB (`Database__Provider=SqlServer … migrate`), rehearse in staging, confirm idempotent re-run, and **validate the append-only trigger** (an UPDATE/DELETE on `inventory_transactions` must be rejected).
3. WebDeploy to MonsterASP.NET with publish-profile secrets; run `scripts/smoke.sh`.
4. Add **TLS at the edge** (pilot URL is `http://` today).
5. Drills: `backup.sh` → `restore.sh` → reconcile→rebuild → **drift = 0**; `rollback.sh` to the previous image.
6. Deploy the **pilot** to real users; wire dashboards + alerts; capture feedback (feeds ROADMAP Wave A).
7. Least-privilege DB role (app role cannot UPDATE/DELETE the ledger).

### PHASE-11 (clients)
- Live OIDC login + E2E vs a running API; Android/iOS/MacCatalyst MAUI heads (SDKs/emulators/signing); MAUI offline single-flush on a device.

## Small carry-over
- BACKLOG **B-31**: OpenAPI response-type refinement (typed `/me` + `/dashboard/summary`, declared decimals) → regenerate the SDK.
- **KI-005**: negative-stock override persistence — relax `ck_stock_balances_non_negative`? (own ADR).
- Tag the RC (maintainer action; `docs/RELEASE_NOTES_RC.md`).

## Standing reminders
- API is the single source of truth; clients hold no inventory rules.
- Keep the RC gate green: root `dotnet build -warnaserror`; server suite 150 pass / 3 Docker-gated skips; client SDK smoke 6 pass.
- Two migration sets stay in lockstep with the model (regeneration commands in `docs/DEPLOYMENT.md`).
- Never commit secrets (`.env`, certs, `constring.txt`, `*.publishSettings` gitignored).
- Update memory files + CHANGELOG at session end.
