# Phase 4 report: cases, lifecycle, assignments, audit and history

Status: **implemented and locally verified**. Docker/Testcontainers verification remains
**not verified** because Docker is absent on this machine. LocalDB was used for every database-backed
test.

## Scope delivered

### Cases

- `GET /api/v1/cases` — role-scoped, paged list with workspace scope, title/case-number/reference
  prefix search, status, priority, investigator and created-date filters, and whitelisted sorting
  (created, updated, title, status; asc/desc). Page size is capped at 100.
- `POST /api/v1/cases` — Supervisor-only. Generates the case number, stores description, reference
  number, priority and up to 10 tags, optionally assigns active Investigators, writes the audit rows
  and returns the full detail.
- `GET /api/v1/cases/{caseId}` — readable by workspace Supervisors and actively assigned
  Investigators; everyone else receives 404.
- `PUT /api/v1/cases/{caseId}` — Supervisor-only edit with required base64 `rowVersion`; stale writes
  return 409.
- `PATCH /api/v1/cases/{caseId}/status` — Supervisor-only lifecycle change using a fixed transition
  whitelist; invalid or repeated status changes return 409; closing records `ClosedAtUtc`.
- `DELETE /api/v1/cases/{caseId}` — Supervisor-only soft delete. The case disappears from reads; the
  audit rows remain append-only.

### Assignments

- `POST /api/v1/cases/{caseId}/assignments` — assigns an active Investigator. Re-assigning a
  previously revoked investigator reactivates the existing row. Duplicate active assignment → 409;
  inactive member, outsider or Supervisor target → 400.
- `DELETE /api/v1/cases/{caseId}/assignments/{investigatorId}` — revokes the active assignment and
  immediately removes the investigator's read access (subsequent requests return 404).
- Initial assignment is also supported atomically during case creation.

### Audit and history

- Case lifecycle (`CaseCreated`, `CaseUpdated`, `CaseAssigned`, `CaseClosed`, `CaseDeleted`) writes
  `AuditLogs` rows in the same `SaveChanges` as the change, with correlation id and actor metadata.
- `GET /api/v1/cases/{caseId}/history` — newest-first, paged projection of the append-only log for
  that case, with an optional action filter.
- `GET /api/v1/workspaces/{workspaceId}/history` — workspace change log for any active member, with
  optional entity-type and action filters. Non-members receive 404.
- No endpoint can update or delete audit rows; the database trigger still rejects it.

### Dashboard

- `GET /api/v1/dashboard/summary` — role-scoped totals, cases by status and priority, recent cases,
  recent activity and a seven-day activity series.
- Investigators only count/receive cases they are actively assigned to; Supervisors receive their
  whole supervised workspaces.
- Evidence, analysis-run, finding and report metrics are returned in `unavailableMetrics` instead of
  fabricated zeros because their backend arrives in Phases 5–7.

## Authorization decisions

| Action | Non-member | Investigator (unassigned) | Investigator (assigned) | Supervisor |
|---|---|---|---|---|
| List cases | Empty (non-scoped) or 404 (scoped) | Only assigned | Only assigned | Whole workspace |
| Read case and case history | 404 | 404 | 200 | 200 |
| Create case | 404 | 403 | 403 | 201 |
| Edit / status / delete / assign / unassign | 404 | 404 (case hidden) or 403 (case visible) | 404 or 403 for supervisor actions; 200 only if assigned | 200/204 |
| Workspace history | 404 | 200 | 200 | 200 |
| Dashboard | Own data only | Assigned cases only | Assigned cases only | Supervised workspaces |

Object-level checks run before role checks: a case the caller cannot read is reported as 404 even
when the action would otherwise be supervisor-only. A confirmed, assigned Investigator who attempts a
Supervisor action receives 403.

## Security controls

| Control | Implementation |
|---|---|
| Deny-by-default | Fallback policy unchanged; all case/dashboard routes are class-level `[Authorize]`. |
| Object-level authorization | `CaseAccessService` resolves membership and active assignment; null → 404. |
| Role enforcement | Supervisor-only create/edit/status/delete/assignment. |
| Concurrency | SQL Server `rowversion` returned as base64; stale → 409; malformed → 400. |
| Lifecycle integrity | Fixed transition dictionary; terminal Archived; repeated status → 409. |
| Assignment integrity | Target must be an active Investigator in the same workspace; unique pair. |
| History safety | Read-only audit projection; no mutation endpoint; no secrets in details. |
| Pagination | Every list/history endpoint clamps to a hard maximum of 100. |
| Validation | FluentValidation for create/update/status/assign and all list/history query models. |
| DTO-only boundary | Case contracts only; no EF entity is bound or returned. |
| Soft delete | Query filter hides deleted cases; audit history retained. |
| Honest metrics | Unavailable dashboard metrics are named, not faked. |

## Verification evidence

Environment: Windows, SQL Server LocalDB (`(localdb)\MSSQLLocalDB`), Release configuration,
`FORENSIQ_TEST_SQLSERVER_CONNECTION` set for the run.

| Gate | Result |
|---|---|
| `dotnet build -c Release` | Succeeded, 0 warnings, 0 errors |
| `dotnet test -c Release --no-build` | **69 passed, 0 failed, 0 skipped** (25 s) |
| `dotnet format --verify-no-changes --no-restore` | Exit 0 |
| `dotnet list ForensIQ.sln package --vulnerable --include-transitive` | No vulnerable packages reported |
| Secret scan (`SigningKey`/`Password`/`ApiKey` literals) | Only documented demo/test passwords found |
| Docker/Testcontainers | Not verified (Docker unavailable) |

### New tests (`CaseEndpointsTests`, 5)

1. Supervisor creates a case and assigns an Investigator; the Investigator gains read access,
   loses it on revocation and regains it on re-assignment. Investigator creation → 403; duplicate
   assignment → 409; outsider and Supervisor targets → 400; history contains `CaseCreated` and
   `CaseAssigned`.
2. Lifecycle: edit with the current row version succeeds, stale row version → 409, Open → UnderReview
   → 409, Investigator status change → 403, valid transitions reach Closed with `closedAtUtc`, Closed
   offers only Archived, duplicate reference → 409, Investigator delete → 403, Supervisor delete →
   204 and the case is gone.
3. Non-member and unassigned-investigator probes on every case route return 404 with
   `application/problem+json`; a missing id also returns 404; scoped list for a foreign workspace →
   404; workspace history is readable by a member and 404 for an outsider; after assignment the
   Investigator can read case history.
4. Case list scoping: Supervisor sees 2, Investigator sees 1; priority and search filters; page 2 of
   pageSize 1; `pageSize=500` → 400; a foreign `workspaceId` → 404.
5. Dashboard: Supervisor totals/counts/recent cases, unavailable metrics, closed-case count;
   Investigator only sees the assigned case; outsider sees zero cases with their personal workspace
   count.

## Files added or changed

New:

- `src/ForensIQ.Api/Contracts/Cases/CaseContracts.cs`
- `src/ForensIQ.Api/Services/CaseAccessService.cs`, `CaseService.cs`, `HistoryService.cs`,
  `DashboardService.cs`
- `src/ForensIQ.Api/Controllers/CasesController.cs`, `DashboardController.cs`
- `tests/ForensIQ.Tests/Endpoints/CaseEndpointsTests.cs`
- `docs/PHASE_4_REPORT.md`

Updated:

- `src/ForensIQ.Api/Validation/Validators.cs` (case, assignment and history query validators)
- `src/ForensIQ.Api/Controllers/WorkspacesController.cs` (workspace history endpoint)
- `src/ForensIQ.Api/DependencyInjection/ApiServiceCollectionExtensions.cs` (service registrations)
- `docs/ASSUMPTIONS.md` (decisions 72–83)
- `docs/AUTHORIZATION_MATRIX.md` (case/dashboard/history matrix and negative tests)
- `docs/TRACEABILITY.md` (Phase 4 gate, workflow and audit status)

## Limitations and honest notes

- **Docker/Testcontainers remains unverified.** All SQL Server evidence is LocalDB.
- **Case deletion is soft** and there is no restore endpoint or deleted-case history view.
- **Case numbers use a random suffix with no retry loop.** A collision returns 409 rather than
  silently retrying; the probability is negligible but it is not proven impossible.
- **Search is a prefix match**, not full-text. Full-text search is a later enhancement.
- **Dashboard aggregates are computed per request** without caching. Phase 9 measures and optimises
  performance; the response is role-scoped and paginated lists remain separate.
- **Audit details are intentionally small JSON objects** (ids, statuses, priorities). They never
  contain passwords, tokens, evidence bytes or AI prompts.
- **The history endpoints return the stored `detailsJson` string** so the UI can render it, but the UI
  must escape it as text. No HTML is produced server-side.
- The frontend does not exist yet at this gate; the approved first slice starts now.
- The working directory is not a git repository, so none of these changes are committed.
