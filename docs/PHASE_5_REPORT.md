# Phase 5 report: resumable upload, hashing, custody and raw-dump deletion

Status: **implemented and locally verified; awaiting explicit approval before Phase 6**.

SQL Server verification used disposable LocalDB databases only. Docker/Testcontainers remains
**not verified** because Docker is unavailable on this machine. The Phase 6 terminal `finally` hook is
**not wired yet**; the shared deletion service it will call is implemented and swept in Phase 5.

## Scope delivered

### Resumable upload APIs

| Method | Route | Result |
|---|---|---|
| GET | `/api/v1/cases/{caseId}/evidence` | Paged evidence list, max 100 per page. |
| POST | `/api/v1/cases/{caseId}/evidence/uploads` | Starts an upload; creates metadata, session and first custody row in one transaction. |
| GET | `/api/v1/evidence/uploads/{sessionId}` | Real chunk index/size progress for the session creator. |
| POST | `/api/v1/evidence/uploads/{sessionId}/chunks` | Multipart `index` + `chunk`; exact sequential length. |
| POST | `/api/v1/evidence/uploads/{sessionId}/complete` | Streams the stored bytes through SHA-256, then verifies optional client hash. |
| DELETE | `/api/v1/evidence/uploads/{sessionId}` | Aborts an open session and removes partial bytes. |
| GET | `/api/v1/evidence/{evidenceId}` | Evidence detail with latest session and recent custody rows. |
| POST | `/api/v1/evidence/{evidenceId}/verify` | Re-hashes the stored bytes by streaming. |
| GET | `/api/v1/evidence/{evidenceId}/download` | Streams original bytes with range processing; records custody. |
| GET | `/api/v1/evidence/{evidenceId}/custody` | Paged append-only custody history, max 100. |
| DELETE | `/api/v1/evidence/{evidenceId}` | Metadata soft delete only; does **not** delete bytes. |
| POST | `/api/v1/evidence/{evidenceId}/raw-dump/deletion` | Explicit, authorised, honest raw-dump removal. |

Chunk writes are sequential: a duplicate, out-of-order or replayed chunk returns 409. A write failure
truncates the file back to its previous length. Expired sessions are failed by the sweep and their
partial bytes are removed. Evidence is written under a configured protected root using a random
server-generated name; the sanitised client name is display-only. Default limits are 2 GiB per dump,
8 MiB per chunk, 24-hour sessions, `.raw/.vmem/.dmp/.mem` allow-list and a 300-second sweep interval.
Executable extensions are rejected by the options validator. These are safety quotas, not billing
quotas.

### Integrity, custody and audit

- SHA-256 is computed server-side while streaming from disk; there is no whole-dump byte array.
- The optional client hash is advisory input; a mismatch rejects the upload and records `Rejected`
  state/session rather than accepting the bytes.
- `IncrementalHash` is used for later verification; no evidence content or client hash is logged.
- Append-only custody rows cover `Created`, `UploadStarted`, `UploadCompleted`, `HashVerified`,
  `Downloaded` and `RawDumpDeleted`; audit rows share the same unit of work as state changes.
- Plausibility is limited to positive size plus an allowed extension on the random storage name.
  There is no universal memory-image magic signature and none is claimed.

### Deletion and sweep

- Metadata soft delete and raw-byte deletion are separate operations. Hiding an evidence row never
  silently destroys bytes an analysis may still need.
- `RawDumpDeletionService` is the single honest deletion path used by manual deletion and the sweep;
  Phase 6 will reuse it from the terminal `finally` block.
- Outcomes are `Succeeded`, `Failed`, `NotRequested` or `NotSupported`. Missing files are an
  idempotent `Succeeded` with verification text stating that no bytes were deleted. Provider errors
  remain `Failed`; no failure is reported as success. Method and verification are stored on evidence,
  the optional analysis run, custody and audit.
- `FileSystem.Delete` and `FileSystem.Missing` are the only methods used. No secure overwrite,
  encryption/key destruction or physical erasure is claimed.
- `RawDumpSweepWorker` is an in-process `BackgroundService`. `RawDumpSweeper` cleans expired upload
  sessions and terminal analysis runs whose raw dump was missed. Durable `JobRecords` leases
  deduplicate hourly work, retry failed sweeps up to five attempts and then dead-letter them. The
  coordinator is single-instance only.

## Authorization decisions

| Action | Anonymous | Outsider / unassigned Investigator | Assigned non-uploader | Uploader or Supervisor |
|---|---|---|---|---|
| Evidence list/session/detail/download/custody | 401 | 404 | 200 | 200 |
| Start upload / chunk / complete / abort | 401 | 404 | 404 | 200/201 |
| Verify | 401 | 404 | 403 | 200 |
| Metadata soft delete / raw-dump deletion | 401 | 404 | 403 | 200 |

Object-level case and session checks run before role checks; hidden resources return 404 so existence
does not leak across tenants. Evidence deletion routes additionally require the uploader or a
Supervisor. Full route rules are in `docs/AUTHORIZATION_MATRIX.md`.

## Verification evidence

Environment: Windows, .NET 8 target, Release configuration, SQL Server LocalDB via
`FORENSIQ_TEST_SQLSERVER_CONNECTION`. Commands were run on 2026-12-16.

| Gate | Result |
|---|---|
| `dotnet build ForensIQ.sln -c Release --nologo` | Succeeded, **0 warnings, 0 errors** |
| `dotnet format ForensIQ.sln --verify-no-changes --no-restore` | Exit 0 |
| `dotnet ef migrations has-pending-model-changes --project src/ForensIQ.Infrastructure --startup-project src/ForensIQ.Infrastructure` | "No changes have been made to the model since the last migration"; emits two design-time query-filter warnings for the new required navigations |
| `dotnet test ForensIQ.sln -c Release --no-build --nologo` with LocalDB connection | **88 passed, 0 failed, 0 skipped** (36 s) |
| `dotnet test tests/ForensIQ.Tests/ForensIQ.Tests.csproj -c Release --no-build --nologo --filter "FullyQualifiedName~EvidenceEndpointsTests"` | **2 passed, 0 failed, 0 skipped** (28 s) |
| `dotnet list ForensIQ.sln package --vulnerable --include-transitive` | No vulnerable packages in any project |
| Basic hardcoded-secret scan (CI regex over `src/*.cs,*.json`) | One match only: documented seeder demo password; no real secret |
| `npm.cmd run build` (frontend unchanged) | Exit 0; Vite chunk-size advisory warning remains |
| `npm.cmd run lint` (frontend unchanged) | Exit 0; 1 known warning in `web/src/pages/CreateCasePage.tsx` |
| `npm.cmd test` | 7 test files, **15 tests passed** |
| Docker / Testcontainers | **Not verified** — Docker unavailable |
| Non-LocalDB SQL Server deployment | **Not verified** |
| Phase 5 throughput/latency measurement | **Not verified** — correctness tests only |

The known frontend warnings are carried forward from Phase 4 and were not introduced or changed by
Phase 5. They are recorded here rather than presented as a clean frontend gate.

### New endpoint tests (`EvidenceEndpointsTests`, 2)

1. `Resumable_upload_streams_hashes_verifies_and_records_custody`: anonymous probes on all 11 new
   routes return 401; outsider and unassigned-investigator probes return 404; forbidden extension →
   400; path-traversal file name is sanitised and never used on disk; out-of-order, duplicate and
   replayed chunks → 409; early complete and wrong client hash → 422 and rejected state; correct
   upload stores the expected SHA-256; assigned non-uploader can read but receives 403 on verify,
   metadata delete and raw-dump deletion; Supervisor verify succeeds; download bytes match; custody
   contains all expected actions; page size 500 → 400; list is role-scoped; abort works only for the
   uploader.
2. `Raw_dump_deletion_is_authorised_idempotent_and_swept`: outsider raw-dump deletion → 404;
   uploader deletion returns `Succeeded`/`FileSystem.Delete` and removes the file; repeat deletion is
   idempotent; download/verify after deletion → 409; metadata soft delete then hides the row; a
   forced sweep deletes the missed raw dump of a terminal `Completed` run and appends
   `RawDumpDeleted`; an expired open session is marked `Expired` with evidence `Failed`.

## Files added or changed

New:

- `src/ForensIQ.Api/Contracts/Evidence/EvidenceContracts.cs`
- `src/ForensIQ.Api/Controllers/EvidenceController.cs`
- `src/ForensIQ.Api/Logging/EvidenceLog.cs`
- `src/ForensIQ.Api/Services/EvidenceService.cs`, `EvidenceAccessService.cs`, `CustodyService.cs`,
  `RawDumpDeletionService.cs`, `RawDumpSweeper.cs`, `RawDumpSweepWorker.cs`
- `src/ForensIQ.Core/Configuration/StorageOptions.cs`
- `src/ForensIQ.Core/Security/UploadRules.cs`
- `src/ForensIQ.Infrastructure/Configuration/StorageOptionsValidator.cs`
- `tests/ForensIQ.Tests/Endpoints/EvidenceEndpointsTests.cs`
- `tests/ForensIQ.Tests/Security/UploadRulesTests.cs`
- `docs/PHASE_5_REPORT.md`

Updated:

- `src/ForensIQ.Core/Storage/IEvidenceStorage.cs` (append/truncate/deletion operations)
- `src/ForensIQ.Infrastructure/Storage/LocalEvidenceStorage.cs`
- `src/ForensIQ.Api/Validation/Validators.cs`
- `src/ForensIQ.Api/DependencyInjection/ApiServiceCollectionExtensions.cs`
- `src/ForensIQ.Api/appsettings.json`, `.env.example`, `docker-compose.yml`
- `src/ForensIQ.Core/Entities/Evidence.cs` and
  `src/ForensIQ.Infrastructure/Persistence/Configurations/EvidenceConfigurations.cs`
  (navigation properties only; no column or migration change)
- `tests/ForensIQ.Tests/Storage/LocalEvidenceStorageTests.cs`,
  `tests/ForensIQ.Tests/Configuration/OptionsValidationTests.cs`,
  `tests/ForensIQ.Tests/Infrastructure/TestEnvironment.cs`
- `docs/ASSUMPTIONS.md` (decisions 84–90)
- `docs/AUTHORIZATION_MATRIX.md`, `docs/TRACEABILITY.md`, `docs/IMPLEMENTATION_AUDIT.md`,
  `docs/EVIDENCE_LIFECYCLE.md`, `docs/SECURITY.md`, `docs/ARCHITECTURE.md`,
  `docs/DATABASE.md`, `docs/PERFORMANCE.md`

No package was added. `docs/erd.md` and the migration were not changed because no column, index or
relationship on disk changed.

## Limitations and honest notes

- The sweep worker is in-process and single-instance. `JobRecords` provide durable leases and retry
  state, but there is no distributed coordinator.
- The EF design-time tool warns that soft-deleted `Evidence` is the required principal of the new
  `EvidenceCustodyLog`/`UploadSession` navigations. No migration or column changed, and the ERD test
  passes; the runtime access service uses `IgnoreQueryFilters()` when deleted evidence must be read.
  This warning is recorded rather than hidden.
- The Phase 6 terminal `finally` path is not wired yet. The shared deletion service is ready, and the
  sweep covers orphaned terminal runs, but a Phase 6 success/failure/cancel test is still required.
- Deletion is file-system deletion with explicit verification. No secure overwrite, encryption/key
  destruction or physical erasure is claimed; SSD, cloud, COW, snapshot, replica and backup
  limitations remain.
- A deleted raw dump is gone for analysis purposes. Plugin/normalised outputs are retained in later
  phases; a fresh Volatility run requires a fresh upload.
- Docker/Testcontainers was unavailable, so all database-backed evidence is LocalDB-only.
- The frontend does not call these endpoints yet. No visual parity or pixel-perfect claim is made;
  full visual work remains deferred until after Phase 7 as approved.
- Performance was not measured; Phase 9 will record commands, environment, p50/p95 and query counts.

## Attention / next phase

Awaiting explicit approval to begin **Phase 6** (integrations/interfaces/mocks/contracts, pipeline,
normaliser, one logical AI call per run, scoring, and the terminal `finally` deletion hook). The two
carried-over frontend warnings should be addressed in frontend/hardening work, not silently ignored.

The working directory is not a git repository, so none of these changes are committed.
