# Evidence lifecycle and UI state mapping

Status: **Phase 5 backend implemented; Evidence frontend slice implemented against the real APIs**.
This document is the single source of truth for how the backend evidence and analysis states are
presented in the UI, and for the truthful display of raw-dump deletion. Phase 5 added the real
upload/verify/download/custody and explicit deletion APIs. The Evidence list, upload and details
screens now consume them; analysis-run labels remain future work because the Phase 6 API does not
exist yet.

Evidence is **manually uploaded by an investigator**. ForensIQ does not acquire memory automatically,
does not monitor endpoints, and does not claim a live agent. There is no hidden demo mode: every value
shown in the UI must come from the API and database.

## Stored states

`Evidence.EvidenceStatus` (`EvidenceStatus` enum, stored as a string):

| Stored value | Meaning |
|---|---|
| `Created` | Metadata row created; the upload has not started. |
| `Uploading` | Chunks are being received. Real progress comes from `UploadSessions`. |
| `Uploaded` | All bytes received; server-computed SHA-256 recorded. |
| `Verified` | Integrity verified; ready to start analysis. |
| `Rejected` | Rejected by extension/format/size validation or integrity check. |
| `Deleted` | Soft-deleted by a user; hidden from default lists, retained for audit. |
| `Failed` | Upload or verification failed for an operational reason. |

`AnalysisRuns.AnalysisRunStatus` (`AnalysisRunStatus` enum):

| Stored value | Meaning |
|---|---|
| `Queued` | Run accepted and waiting for a worker lease. |
| `Running` | Volatility pipeline is executing; `CurrentStage` and `AnalysisStageEvents` carry real progress. |
| `Completed` | All required stages completed. |
| `CompletedWithWarnings` | Completed, but one or more plugins were skipped/timed out; warnings are listed. |
| `Failed` | The attempt ended in failure; `FailureReason` explains it. |
| `Cancelled` | Cancelled before completion. |

Evidence and each analysis run are separate records. A new attempt on the same evidence increments
`AttemptNumber`; previous runs remain history and are not overwritten.

## Required UI labels

The approved UI uses five primary evidence labels. They are **derived**, never stored as a separate
fake state. Precedence, highest first:

| Priority | Condition | UI label | Meaning / action |
|---|---|---|---|
| 1 | `Evidence.EvidenceStatus = Deleted` | **Deleted** (additional honest state, hidden from default list) | Soft-deleted; only visible with an explicit include-deleted view. |
| 2 | `Evidence.EvidenceStatus = Rejected` or `Failed` | **Failed** | Upload/validation failed; show the real reason and allow a new upload. |
| 3 | Latest run `Failed` | **Failed** | Analysis failed; show `FailureReason` and allow a retry attempt. |
| 4 | Latest run `Cancelled` | **Cancelled** (additional honest state) | Show who/when cancelled; allow a retry attempt. |
| 5 | Latest run `Queued` | **Queued** | Accepted; show queue position only if the API returns one, never a made-up number. |
| 6 | Latest run `Running` | **Processing** | Show only real `CurrentStage` + stage timestamps + plugin statuses. |
| 7 | Latest run `Completed` or `CompletedWithWarnings` | **Analyzed** | Link to results; warnings are visible for `CompletedWithWarnings`. |
| 8 | `Evidence.EvidenceStatus = Created` | **Uploading** (additional honest state) | Upload not started; show 0 bytes received, not a fake spinner. |
| 9 | `Evidence.EvidenceStatus = Uploading` | **Uploading** | Real bytes/chunks received versus total. |
| 10 | `Evidence.EvidenceStatus = Uploaded` | **Uploaded** | Bytes received and hashed; offer Start Analysis. |
| 11 | `Evidence.EvidenceStatus = Verified` with no run | **Uploaded** | Ready to analyze; show "Integrity verified" as a detail badge. |

Rules:

- **Processing is not a percentage.** `CurrentStage` plus `AnalysisStageEvents` (stage, status, real
  start/end time, error) and `PluginRuns` statuses drive the Analysis Status screen. No fabricated
  progress bar, percent, or ETA is stored or displayed.
- **Analyzed does not mean confirmed.** Results are observations and advisory AI interpretation. A
  finding is only "Confirmed" after a human investigator verifies it.
- **Failed and Cancelled expose the truth.** Show the stored error/reason (escaped on output) and the
  retry action. Do not silently retry and report success.
- **Uploading/Deleted/Cancelled are extra honest states.** The five approved labels remain the primary
  set; the extra labels prevent lying while a file is still uploading or after deletion/cancellation.

## Implemented frontend mapping

The Evidence UI now implements the following part of the table above:

| Stored state | UI shown today |
|---|---|
| `Created`, `Uploading` | **Uploading**, with bytes/chunks read from the upload session. |
| `Uploaded`, `Verified` (no run) | **Uploaded**, with a separate SHA-256 verification badge when `verifiedAtUtc` is present. |
| `Rejected`, `Failed` (evidence itself) | **Failed**, with a visible integrity warning when applicable. |
| `Deleted` | **Deleted**; hidden from the default list and only shown where an explicit include-deleted view exists. |

Run-derived labels (`Queued`, `Processing`, `Analyzed`, run `Failed` and `Cancelled`) are deliberately
**not** rendered yet. The Evidence Details screen says that analysis endpoints arrive in Phase 6 and
renders empty analysis sections instead of fabricating a stage, percentage or result. The upload
screen derives progress only from `receivedBytes`, `receivedChunks` and `totalChunks` returned by the
server; it never uses a timer or a local counter.

Resume after a browser reload requires selecting the same file name and size again. JavaScript cannot
retain a `File` handle across reloads, so the UI stores session identifiers locally and treats
`GET /evidence/uploads/{sessionId}` as the authoritative source for the next chunk index. The UI does
not send a client hash; the server-computed SHA-256 is the only integrity value displayed.

## Case-scoped list filtering

`GET /api/v1/cases/{caseId}/evidence` is the evidence list; it is case-scoped, paginated (hard maximum
100) and object-level authorized. It accepts `status`, `includeDeleted` (Supervisor only), `search`
and `evidenceType`. A trimmed `search` term is an indexed prefix match on the display `FileName` and
the SHA-256 `IntegrityHash`, plus an exact numeric evidence `Id` when the term is an integer;
`evidenceType` is an exact type match. Infix/substring/fuzzy search is not supported. The server
applies filters before pagination, so `totalCount` describes the filtered set; frontend page-only
filtering is not a substitute for these parameters.

## Raw memory dump deletion

The raw dump exists only while it is needed. Phase 5 exposes an explicit authorised deletion
endpoint and a sweep worker that cleans terminal runs and expired uploads; the Phase 6 `finally`
block will call the same `RawDumpDeletionService` when processing completes. The database records the
real outcome in `Evidence` and `AnalysisRuns`:

| Stored `DeletionOutcome` | UI text | Notes |
|---|---|---|
| `NotRequested` | "Raw memory image retained" | Upload/analysis not terminal yet, or deletion not attempted. Show the honest current state. |
| `Succeeded` | "Raw memory image deleted at {time} ({method})" | `RawDumpDeletionVerification` is shown when present. Never say "securely erased" or "wiped". |
| `Failed` | "Raw memory image deletion failed; the file may still exist" | Show the verification detail and the time; offer no false reassurance. |
| `NotSupported` | "Storage does not support verified deletion" | The metadata row and hash remain; the bytes may be gone or not, and the UI says so. |

Additional rules:

- After deletion, the `Evidence` metadata row, SHA-256, custody log and analysis outputs remain so
  results stay explainable.
- Deletion outcome is shown on both the Evidence Details screen and the Analysis Status screen; they
  read the same fields and must never disagree.
- A deletion failure is a real state, not an error toast that disappears. It stays visible until a
  later retry updates the outcome.
- Evidence in `Uploading`, `Uploaded` or `Verified` state still has its raw dump; the UI must not show
  "deleted" until the backend records a terminal deletion outcome.
- No download action is offered for a raw dump that the backend reports as deleted. Phase 5 download
  and verify endpoints enforce the same rule server-side with 409.
- Metadata soft delete (`DELETE /api/v1/evidence/{id}`) and raw-dump deletion
  (`POST /api/v1/evidence/{id}/raw-dump/deletion`) are different operations; hiding an evidence row
  never silently destroys bytes an analysis may still need.

## Lifecycle summary

```text
Created -> Uploading -> Uploaded -> Verified -> (Queued -> Running -> Completed | CompletedWithWarnings | Failed | Cancelled)
   |           |            |            |
   +-----------+------------+------------+-> Rejected / Failed   (no analysis)
                                            -> Deleted            (soft delete, retained for audit)

Terminal run -> raw dump deleted (finally / sweep) -> outcome recorded on Evidence and AnalysisRun
```

## Responsibility split

- **Backend** owns the stored state, real timestamps, hashes, stage events, plugin outcomes and
  deletion outcome. It never returns a fabricated progress percentage.
- **Frontend** maps the stored state to the labels above and renders loading/empty/error/offline/retry
  states. It must not invent intermediate states, counters or success messages.
- **Tests** (Phase 8) assert the mapping for every stored state and both deletion outcomes, including
  the `CompletedWithWarnings`, `Failed` and deletion-failure views.
