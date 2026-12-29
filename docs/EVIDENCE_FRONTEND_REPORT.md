# Evidence frontend slice report

Status: **implemented and locally verified against the real Phase 5 backend; awaiting approval before Phase 6**.

This is the approved follow-up slice to the Phase 5 gate. It connects the Evidence list, upload and
details screens to the real API and records the requested dark/light visual evidence. No schema,
migration or report-export ZIP changed. No billing, plan, credit or payment concept was introduced.

## What works end to end

- **Evidence list** (`/evidence`): case-scoped paged list from `GET /cases/{caseId}/evidence`, with
  real server-side status, file-type and prefix-search filters. Server-computed SHA-256, documented
  status labels, uploader, size and recorded deletion outcome are rendered from DTOs. The case
  selector is populated from the authorized cases API, not from seed data in the bundle.
- **Evidence upload** (`/evidence/upload`): drag/drop or file selection, client-side safety checks,
  real `POST uploads` → sequential multipart `chunks` → `complete` flow. Progress is derived only
  from server `receivedBytes`, `receivedChunks` and `totalChunks`; there is no timer or invented
  percentage. The completed SHA-256 comes from the server and has a copy button.
- **Resume**: an unfinished session is stored locally with case, name, size and server session id.
  After reconnect/reload the user reselects the same file; `GET /evidence/uploads/{sessionId}` is
  authoritative for the next index. A different file cannot hijack the session.
- **Evidence details** (`/evidence/:evidenceId`): real detail DTO, append-only custody history,
  verification and download actions, and honest raw-dump deletion state with time, method,
  verification text and storage limitations. Download/re-verify are disabled when the backend says
  the bytes are absent or deletion was attempted without success. A successful deletion never
  implies the dump is still stored.
- **Sidebar and breadcrumbs**: the Evidence item is enabled and all three routes have breadcrumbs.
- **Analysis area is intentionally inert**: no stage, percent, result or AI interpretation is
  fabricated. The screen says analysis endpoints arrive in Phase 6.

## Backend enhancement included

The existing list endpoint did not support the requested search/type filters, so the narrow backend
change was implemented rather than simulated in the browser:

- `EvidenceListQuery` gained `Search` and `EvidenceType`.
- `EvidenceListQueryValidator` caps search at 256 characters and validates the enum values. The
  initial `IsInEnum()` on a nullable `int` rejected valid `1`; it was replaced with an explicit
  `MemoryDump`/`Other` check.
- `EvidenceService.ListAsync` applies parameterized `AsNoTracking` predicates before counting and
  paging: trimmed `LIKE 'term%'` on file name and SHA-256, exact numeric id, and exact type.
- The new SQL-backed test originally uploaded `0123456789` bytes while claiming the hash of
  `abcdefghij`; its helper now sends the actual payload for each upload.

No EF entity, column, index, relationship or migration changed.

## Gate evidence (2026-12-17)

Commands were run from the workspace root unless the web row says otherwise. Release configuration
and SQL Server LocalDB were used; the connection string was process-scoped and is not recorded.

| Gate | Result |
|---|---|
| `dotnet build ForensIQ.sln -c Release --nologo` | Build succeeded, **0 warnings, 0 errors** |
| `dotnet format ForensIQ.sln --verify-no-changes --no-restore` | Exit 0 |
| `dotnet test ForensIQ.sln -c Release --no-build --nologo` with `FORENSIQ_TEST_SQLSERVER_CONNECTION` | **89 passed, 0 failed, 0 skipped** |
| `dotnet list ForensIQ.sln package --vulnerable --include-transitive` | No vulnerable packages in any project |
| Hardcoded-secret literal scan over C#/JSON source | Only documented seeder demo password, test password literals and intentionally invalid option-test values |
| `npm.cmd run build` | Exit 0; Vite advisory: `index-CGITKmre.js` is 603.27 kB (>500 kB) |
| `npm.cmd run lint` | Exit 0, no warnings |
| `npm.cmd test` | **12 files, 31 tests passed** |
| `npm.cmd run test:e2e` | **1 passed** in 10.1 s, including real `.mem` upload and list verification |
| Docker / Testcontainers | **Not verified** — unavailable on this machine |
| Non-LocalDB SQL Server | **Not verified** |
| Manual pixel review | **Not performed** |

The earlier Phase 4 `react(set-state-in-effect)` lint warning in `web/src/pages/CreateCasePage.tsx`
was fixed while touching the frontend, so the current lint gate is clean.

## Visual evidence

Dark and light 1440×1024 captures and Stitch comparisons are recorded in `docs/UI_VERIFICATION.md`:

- `10-evidence-list*.png` from `design/stitch/*10. Case Evidence Library.png`
- `11-evidence-upload*.png` from `design/stitch/*11. Evidence Upload & Registration.png`
- `12-evidence-details*.png` from `design/stitch/*12. Investigation Workspace.png`

The third source PNG is a different page; Evidence Details was built from `docs/UI_DESIGN_SPEC.md`
§4.12. The comparison is retained honestly and is **not** claimed as pixel parity. Metrics were
produced with Python 3.9.13 / Pillow 11.3.0 by `web/scripts/compare_screens.py`.

## Files added or changed

Added:

- `web/src/api/evidence.ts`
- `web/src/lib/evidenceUpload.ts`
- `web/src/pages/EvidenceListPage.tsx`
- `web/src/pages/EvidenceUploadPage.tsx`
- `web/src/pages/EvidenceDetailsPage.tsx`
- `web/src/pages/EvidenceListPage.test.tsx`
- `web/src/pages/EvidenceUploadPage.test.tsx`
- `web/src/pages/EvidenceDetailsPage.test.tsx`
- `web/src/lib/__tests__/evidenceLabels.test.ts`
- `web/src/lib/__tests__/evidenceUpload.test.ts`
- `web/e2e/capture-evidence.mjs`
- `web/scripts/compare_screens.py`
- `docs/EVIDENCE_FRONTEND_REPORT.md`

Updated:

- `web/src/App.tsx`, `web/src/components/layout/Sidebar.tsx`, `web/src/components/layout/TopBar.tsx`
- `web/src/lib/http.ts`, `web/src/lib/format.ts`, `web/src/lib/labels.ts`, `web/src/types/api.ts`
- `web/src/pages/CreateCasePage.tsx`
- `web/e2e/supervisor-flow.spec.ts`
- `src/ForensIQ.Api/Contracts/Evidence/EvidenceContracts.cs`
- `src/ForensIQ.Api/Services/EvidenceService.cs`
- `src/ForensIQ.Api/Validation/Validators.cs`
- `tests/ForensIQ.Tests/Endpoints/EvidenceEndpointsTests.cs`
- `docs/ASSUMPTIONS.md` (items 91–96), `docs/DATABASE.md`, `docs/EVIDENCE_LIFECYCLE.md`,
  `docs/UI_VERIFICATION.md`

No package was added. The workspace is not a git repository, so no changes were committed.

## Limitations and attention

- There is no backend upload-policy endpoint. The UI mirrors documented defaults with bounded build
  configuration; the server remains authoritative.
- Resume after a full reload requires reselecting the same file because a `File` handle cannot be
  serialized into local storage.
- The UI never computes a client hash; it displays only the server SHA-256.
- Analysis buttons are disabled until Phase 6 endpoints exist. Custody, findings, IOCs and reports
  remain future UI work.
- Raw-dump deletion is file-system deletion with explicit verification. No secure overwrite,
  encryption/key destruction or physical erasure is claimed on SSD, cloud, COW, virtualized storage,
  snapshots, replicas or backups.
- The sweep is still in-process and single-instance; Phase 6 must add and test the terminal `finally`
  call through the same `RawDumpDeletionService`.
- Screenshot comparisons show measurable differences, especially in light theme. No human pixel
  review or accessibility audit was performed.
- API and Vite servers used for E2E/capture were stopped after verification.

## Next step

Awaiting explicit approval to start **Phase 6**: integration interfaces and mocks, normalization to
`forensiq.normalized.v1`, one logical AI call per run, deterministic scoring, and raw-dump deletion
from the Volatility terminal `finally` path.
