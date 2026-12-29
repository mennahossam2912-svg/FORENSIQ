# Implementation audit (pre-build)

Date: 2026-12-11. Scope: full repository audit before changing code.

## 1. Repository state
- Working directory `C:\Users\Windows 11\Desktop\Gradproject1` was **empty**. There was no solution, source, database, migration, test, CI, or documentation to preserve.
- No `AGENTS.md` or `SECURITY_AUDIT_PROMPTS.md` existed. This audit created `AGENTS.md` and the working brief.
- A sibling folder `Gradproject1 - Copy` contains an unrelated older prototype. It was read read-only for reference only. It contains billing/credits, SQLite/Postgres switching, global mock flags, unconditional migration/seed at startup, broad Swagger exposure, bcrypt hashing, and no raw-dump deletion lifecycle. **None of it is being migrated or modified.**
- Reference contracts found in that folder (30-plugin list, unified schema v1.0.0, AI OpenAPI sketch) were reviewed. They are starting points only and will be adapted to the current brief.

## 2. Existing components and status
| Area | Status |
|---|---|
| Backend solution | Missing — created in Phase 1 |
| Database / migrations / seed | Missing — Phase 2 |
| Auth / workspaces / authorization | Missing — Phase 3 |
| Cases / assignments / audit / history | Missing — Phase 4 |
| Upload / evidence / custody / dump deletion | Missing — Phase 5 |
| Volatility / normaliser / AI / scoring / jobs | Missing — Phase 6 |
| Findings / IOCs / timeline / reports / chat | Missing — Phase 7 |
| React frontend | Missing (empty `web/`) — Phase 8 |
| Tests / CI / security scans | Missing — introduced with each phase |
| Docs | Missing — created incrementally; this file is the baseline |

## 3. Requirements already implemented
None. Phase 1 is the first implementation phase.

## 4. Architectural decisions to preserve
- Four-project backend: `ForensIQ.Core`, `ForensIQ.Infrastructure`, `ForensIQ.API`, `ForensIQ.Tests`, plus `web/`.
- Dependencies point inward: Core has no Infrastructure/API references; Infrastructure references Core; API references Core + Infrastructure; tests reference all.
- SQL Server + EF Core code-first, one `IEntityTypeConfiguration<T>` per entity, no lazy loading.
- Workspace tenancy and object-level authorization are server-side and deny-by-default.
- Mock/real integration selection is configuration-only.
- Raw dump deletion semantics, AI-once-per-run semantics, and append-only custody/audit are non-negotiable.
- No billing, plans, credits, or payments.

## 5. Risks, dependencies, blockers
- **Docker is not installed on this machine.** Compose/Dockerfile verification is a documented limitation until the environment has Docker.
- **The full report PDF and `SECURITY_AUDIT_PROMPTS.md` are not in the workspace.** The build follows the supplied prompt/addendum; report-only alternatives cannot be independently verified.
- Teammates' real Volatility/AI services are not available. All integration tests run against mocks; HTTP clients and contract docs are still implemented.
- SQL Server is not running locally and Docker/Testcontainers are unavailable here. Phase 1 replaces only the readiness check with a deterministic stub and marks SQL-specific behaviour "not verified". SQL Server remains the only supported provider; SQLite/Postgres/in-memory alternatives are explicitly rejected. Real SQL Server integration tests begin in Phase 2 where a server or Docker is available.
- QuestPDF uses a Community licence (not MIT). It is free for academic/learning use; recorded in `docs/ASSUMPTIONS.md`.

## 6. Phased plan mapped to the build order
1. Solution scaffold, Docker, configuration, Serilog, health checks, ProblemDetails, security headers, CI skeleton.
2. Entities, Fluent API, indexes, migration, seed CLI.
3. Auth, workspaces, invitations, roles, object-level authorization + negative tests.
4. Cases, lifecycle, assignments, audit, History API.
5. Resumable uploads, hashing, evidence lifecycle, custody, dump deletion + sweeper.
6. Integrations/interfaces/mocks/contracts, Volatility pipeline, normalization schema, AI exactly-once, scoring.
7. Findings review, IOCs, timeline, process tree, correlation graph, MITRE, reports/PDF, AI explain/chat.
8. React frontend against the real API: the first slice (design system + auth/dashboard/cases screens) starts after the Phase 4 gate; Phase 8 completes the remaining screens, notifications, drill-down and comparison. Detailed plan in section 10.
9. Hardening, rate limits, CSP, dependency audits, 50k performance seed and measurements.
10. Full automated test run, Playwright, docs, acceptance checklist.

## 7. Phase 1 status (completed 2026-12-11)

Implemented and verified: solution/projects, validated configuration, Serilog + correlation ids,
health endpoints, RFC 7807 error handling, deny-by-default authorization, security headers, CORS
allow-list, rate limits, EF Core/SQL Server wiring, evidence-storage abstraction with traversal
protection, pagination primitives, 38 unit/integration tests, Dockerfile, Compose (api + sqlserver),
CI skeleton, and documentation. Full evidence is in `docs/PHASE_1_REPORT.md`.

Deferred by decision: the Compose `web` service (Phase 8, see `docs/ASSUMPTIONS.md` item 31) and any
database schema/seed work (Phase 2). Docker/Compose and real SQL Server readiness remain
**not verified** on this machine.

## 8. Original Phase 1 scope
Build a running API skeleton with validated configuration, Serilog + correlation IDs, `/health/live` and `/health/ready`, RFC 7807 error handling, security headers, CORS allow-list, rate-limit foundation, Swagger (development only), EF Core/SQL Server wiring, local evidence-storage abstraction, command/query result primitives, unit tests, Dockerfiles/Compose, and documentation.

## 9. Phase 2 status

Implemented and verified (see `docs/PHASE_2_REPORT.md` for exact evidence): 33-table SQL Server model
and Fluent configurations, regenerated `InitialCreate` migration with append-only triggers,
`database/forensiq-schema.sql`, `docs/erd.md`, LocalDB schema integration tests, `ForensIQ.Seeder`
with fake data covering every UI state, and the stored UI design spec. Docker/Testcontainers remain
not verified on this machine. No frontend code was written.

## 10. Frontend plan (updated by the Phase 4 sequencing change)

Inputs already stored in Phase 2 and extended in Phase 4:

- `docs/UI_DESIGN_SPEC.md` — binding layout, token, component, honesty, accessibility and testing rules.
- `design/stitch/` — **all 32 screens exist in both themes** (32 plain dark PNGs and 32 `Light N.`
  PNGs). The earlier 16-screen contract in `design/stitch/README.md` is superseded by this inventory.
- Schema/API support: case priority/reference/tags, evidence description, analysis current stage +
  real stage events, notifications with typed targets, prefix-search indexes, paginated cases,
  assignment history from the append-only log, and role-scoped dashboard aggregates.

Because of the approved change of plan, the first slice is built immediately after the Phase 4 gate:

- Design system: semantic tokens for both themes, theme toggle, shell, sidebar, top bar, buttons,
  inputs, tables, badges, dialogs, toasts.
- Screens: Landing, Login, Register, Forgot Password, Dashboard, Cases List, Create Case, Case
  Details, Assign Investigator.
- Sidebar items without a backend are visibly disabled with an "Not available yet" tooltip.
- Visual verification is recorded in `docs/UI_VERIFICATION.md`; the current model cannot inspect PNG
  pixels, so the agent captures 1440×1024 dark/light screenshots and records the comparison as
  pending human review instead of claiming a match.

Phase 8 remains the final polish and integration pass for the remaining screens.

Build order for Phase 8 (remaining work):

1. **Foundation.** Vite + React + TypeScript strict, Tailwind semantic tokens (dark default, Slate
   light), monospace data font, 4/8 px scale, red focus ring, no blue/navy/cyan/purple/pink/glow/
   glassmorphism/emoji. Theme toggle in the account menu, persisted per user, applied without reload.
2. **Component library first.** Button, inputs, selects, date picker, table, tabs, badges (status and
   severity), modal/confirm, toast, empty state, skeleton, progress, pagination, drawer, breadcrumb,
   sidebar, top bar, charts. `/design-system` renders every component in both themes and is visible
   only in Development builds.
3. **Application shell.** Sidebar order and top bar from the spec; global search; real unread
   notification count; role-based visibility; not-yet-implemented items disabled with a "Not
   available yet" tooltip, never dead links or fake pages.
4. **Public/auth screens.** Landing, Login, Register, Forgot Password. Phase 3 backend endpoints
   (including forgot/reset with hashed one-time tokens and the dev-only email log sink) must exist
   before these screens are marked complete. Generic auth errors, lockout and 429 handling.
5. **Dashboard.** `GET /api/v1/dashboard/summary` (short-TTL cache, role/workspace scoped), 5 stat
   cards, 4 charts with table alternatives, recent cases, recent activity; skeleton/empty/error/
   offline/retry states.
6. **Cases.** List (search, status/priority/investigator/date filters, sort, pagination), Create/Edit
   (Reference Number, Priority, Tags, Supervisor-only assignment, Idempotency-Key, 409 rowversion
   dialog), Details tabs and real workflow stepper, Assign Investigator side panel with assignment
   history from the audit log.
7. **Evidence.** List with backend-state to UI-label mapping, resumable chunk upload with real chunk
   progress and server-computed SHA-256, details with metadata/runs/artifacts/findings/custody,
   truthful raw-dump deletion display, actions by state.
8. **Analysis.** Status page driven by `CurrentStage` + `AnalysisStageEvents` + plugin statuses with
   real timestamps/errors, SSE with polling fallback, no fake percentage; Results page with category
   tabs, server-side search/sort/filter, drawers, virtualization, keyset pagination, documented
   suspicious rules with "why" tooltips.
9. **Search and notifications.** Global Search Results endpoint (`GET /api/v1/search?q=&type=`,
   authorized, paginated, max 100, prefix search), notifications list/page and read state, activity
   history.
10. **Part 2 screens without Stitch exports.** Findings review, Process Tree, Correlation Graph,
    Incident Timeline, MITRE heatmap, IOCs, AI Investigation chat, Reports, Activity History,
    Notifications page, Settings/Profile, Workspace members, Run comparison, Investigations list —
    built in the same design system and restyled to Part 2 exports when supplied.
11. **Verification.** Vitest for components in both themes and key flows; Playwright flow
    login → create case → assign → upload → start analysis → status → results → search plus theme
    persistence; keyboard/ARIA/contrast checks; 1440×1024 dark and light screenshots compared with
    the matching Stitch PNGs; differences listed and fixed in `docs/UI_VERIFICATION.md`.
12. **Honesty checks.** Manual upload copy, AI content labelled "AI interpretation", observed
    artifacts/rule matches/investigator conclusions distinguished, only Confirmed findings in reports
    by default, every demo value traceable to seed data, no fabricated counters or progress.

Definition of done for Phase 8: every enabled nav item reaches a real, authorized, paginated backend
feature with loading/empty/error/retry states in both themes; disabled items are visibly disabled;
the component reference documents the shipped components; visual verification is recorded; the
frontend build, Vitest and Playwright pass; no secrets or hardcoded illustrative data are shipped.

## 11. Phase 5 status (completed 2026-12-16)

Implemented and verified: resumable upload APIs, sequential chunk writes with rollback, streamed
server-side SHA-256, append-only custody entries, evidence list/detail/download/verify/custody reads,
explicit raw-dump deletion separate from metadata soft delete, and the in-process raw-dump sweep with
durable `JobRecords`. The Phase 6 terminal `finally` path is **not yet wired**; it will reuse
`RawDumpDeletionService`. Exact commands and results are in `docs/PHASE_5_REPORT.md`.

Architecture impact: no new project or package was added. `StorageOptions` plus `IEvidenceStorage`
append/truncate operations extend the Phase 1 storage port; API application services own all
business rules; Core and Infrastructure remain free of API dependencies. The only entity change is a
navigation property on `EvidenceCustodyLog` and `UploadSession` to fix generated keys in one unit of
work; no migration is needed because no column changed.

Limitations still open: Docker/Testcontainers is unavailable so SQL verification used LocalDB only;
the sweep worker is single-instance; no encryption/key-destruction provider exists yet, so deletion is
file-system deletion with explicit verification and no secure-overwrite claim; the frontend does not
yet call these endpoints and visual parity remains deferred until after Phase 7.
