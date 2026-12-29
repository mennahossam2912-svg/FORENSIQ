# Demo seed data

Status: **Phase 2**. This document describes exactly what `ForensIQ.Seeder` inserts into a
development database. All data is synthetic: there are no real users, real memory images, real
hashes of real evidence, or real reports. The seeder is a separate console project and is never
called from API startup, the UI, or migrations.

## How to run it

```powershell
dotnet run --project src/ForensIQ.Seeder -- --migrate
```

- `--migrate` is required. Without it the seeder refuses to run.
- The seeder is idempotent: if `supervisor@forensiq.local` already exists it prints
  "Demo data already present; nothing was changed." and exits with code 0.
- It refuses to run in the `Production` environment unless `--allow-production` is also passed.
- The connection string comes from configuration/environment (`ConnectionStrings__Default`), never
  from source.
- Storage files are written under the configured evidence-storage root
  (`Storage__RootPath`), outside the web root.

## Accounts

All three accounts are pre-verified, active, and share the same demo password because this is a
local demo dataset. Emails use the reserved `.local` suffix and cannot receive mail.

| Name | Email | Workspace role |
|---|---|---|
| Sarah Hassan | `supervisor@forensiq.local` | Supervisor of the team workspace and of her personal workspace |
| Omar Khaled | `investigator@forensiq.local` | Investigator in the team workspace; Supervisor of his personal workspace |
| Lina Farah | `analyst@forensiq.local` | Investigator in the team workspace; Supervisor of her personal workspace |

**Demo password:** `ForensIQ!Demo2026`

The password is hashed with ASP.NET Core Identity's `PasswordHasher<User>` (PBKDF2). The plaintext
appears only in this documentation and in the seeder's console summary; it is never stored in the
database, logs, configuration, or source-controlled secrets.

## Workspaces and membership

| Workspace | Type | Owner | Members |
|---|---|---|---|
| Sarah Hassan | Personal | Sarah Hassan | Sarah (Supervisor) |
| Omar Khaled | Personal | Omar Khaled | Omar (Supervisor) |
| Lina Farah | Personal | Lina Farah | Lina (Supervisor) |
| ForensIQ Demo Lab | Team | Sarah Hassan | Sarah (Supervisor), Omar (Investigator), Lina (Investigator) |

One pending invitation exists for `new.analyst@forensiq.local` (Investigator role, expires in four
days). Only its SHA-256 token hash is stored; the token value is not a usable credential and is not
documented as one.

## Fake domain data (row counts verified against `ForensIQ_Design`)

| Table | Rows | What the rows cover |
|---|---:|---|
| `Users` | 3 | Supervisor, investigator, analyst |
| `Workspaces` | 4 | Three personal workspaces plus the team workspace |
| `WorkspaceMembers` | 6 | Roles above, including the owner memberships |
| `WorkspaceInvitations` | 1 | One unaccepted, unexpired invitation |
| `Cases` | 6 | All five case statuses and all four priorities |
| `CaseAssignments` | 5 | Assignment across five of the six cases, with notes |
| `Evidence` | 11 | Every evidence lifecycle state, including `Uploading`, `Rejected`, `Failed`, `Deleted` |
| `EvidenceCustodyLog` | 12 | Created/uploaded/hashed/analysis/deletion custody entries |
| `UploadSessions` | 3 | Completed, paused and rejected resumable uploads |
| `AnalysisRuns` | 7 | `Queued`, `Running`, `Completed`, `CompletedWithWarnings`, `Failed` |
| `AnalysisStageEvents` | 35 | Five stages per run, with completed/pending/running/failed/skipped states |
| `PluginRuns` | 11 | Completed, failed, timed-out, running and pending plugin rows |
| `AnalysisOutputs` | 2 | Retained normalized output metadata and hashes |
| `NormalizedArtifacts` | 3 | One process, one network connection, one service |
| `Investigations` | 5 | One investigation for five of the six cases |
| `InvestigationNotes` | 3 | Investigator notes on three investigations |
| `ForensicFindings` | 4 | Confirmed, pending and low-severity findings with score breakdowns |
| `FindingEvidence` | 4 | Finding-to-evidence links with artifact references |
| `ScoreVersions` | 2 | Explainable deterministic/AI score history |
| `IocItems` | 3 | File hash, file path and IP address indicators |
| `Timelines` | 1 | Timeline for `CASE-2026-001` |
| `TimelineEvents` | 3 | Process-start, network and service events, all suspicious |
| `Reports` | 1 | Generated technical report |
| `ReportVersions` | 1 | Immutable version 1 with a real generated PDF |
| `ReportFindings` | 1 | The confirmed finding included in the report |
| `AiConversations` | 1 | Grounded mock conversation for `CASE-2026-001` |
| `AiMessages` | 2 | One user question and one assistant answer with content hashes |
| `AiOutboxRequests` | 1 | One completed exactly-once AI submission |
| `Notifications` | 5 | Read and unread, four notification types, typed targets |
| `AuditLogs` | 12 | Workspace, case, evidence, analysis, finding and report audit entries |
| `JobRecords` | 4 | Completed, queued, running and failed background jobs |
| `UserTokens` | 0 | None; verification/reset tokens are created on demand |
| `RefreshTokens` | 0 | None; refresh tokens are created by real logins only |

### Cases

| Case number | Title | Status | Priority | Evidence rows |
|---|---|---|---|---|
| `CASE-2026-001` | Ransomware staging on finance workstation | InProgress | High | `finance-ws01.raw` (verified, analysed) |
| `CASE-2026-002` | Phishing document execution on HR laptop | Open | Medium | `hr-laptop.dmp` (uploaded, queued) |
| `CASE-2026-003` | Credential dumping suspicion on domain controller | UnderReview | Critical | `dc01.raw` (verified, completed with warnings) |
| `CASE-2026-004` | Unauthorized tooling on developer workstation | Closed | Low | `dev-ws.mem` (verified, completed) |
| `CASE-2026-005` | Data exfiltration attempt - marketing laptop | Archived | Medium | `marketing.raw` (deleted) |
| `CASE-2026-006` | Malware triage - reception PC | InProgress | High | Six rows covering upload, queue, reject, failed and running states |

Every case stores a fake workspace-unique `ReferenceNumber`, a JSON `Tags` array and a
`CreatedByUserId` of Sarah Hassan. Case titles and descriptions are fictional.

### Evidence

The evidence rows contain **metadata only**. The underlying "memory images" are not written:
the seeder records plausible sizes (tens of MB to 1 GB), synthetic SHA-256 values derived from
fixed strings, and random storage names. The only real files written by the seeder are:

- `analysis/2026/CASE-2026-001/run-1/normalized.json` — a few hundred bytes of normalized JSON.
- `reports/2026/CASE-2026-001/technical-v1.pdf` — a small QuestPDF demo report.

`RawDumpDeletionOutcome` is recorded honestly: rows updated to `Succeeded` state that the synthetic
raw dump is treated as deleted, with method `LocalFileDelete` and a verification note. No claim of
secure overwrite is made, and no real bytes exist to overwrite.

### Findings, timeline and AI

- Confirmed finding: "Suspicious process spawned from a world-writable directory", High, verified by
  the supervisor, with process and network artifact references.
- Pending finding: "Unexpected service binary under Windows\Temp", Medium, awaiting human review.
- Pending finding: "Credential-access tooling attempted LSASS access", Critical, tied to the
  domain-controller run that produced plugin warnings.
- Confirmed low finding: "Unsigned forensic tool installed by developer", policy case.
- Timeline events are all marked suspicious and carry MITRE technique IDs and evidence references.
- The AI conversation uses provider `mock`, model `mock-ai-1`. It is labelled synthetic and is not
  presented as verified fact.

### Notifications and audit

Notifications demonstrate in-app read/unread state and typed targets (`Case`, `Report`,
`AnalysisRun`). Audit entries cover workspace creation, member addition, case creation/closure,
evidence upload, analysis start/completion/failure, finding verification and report generation.
Audit and custody rows are append-only at the database level.

## Deliberate omissions

- No real email addresses, passwords, tokens, keys or connection strings.
- No real memory dumps and no real forensic artefacts.
- No billing, plan, credit or payment data.
- No production data of any kind.

## Reset

The seeder does not drop or truncate existing data. To start over, delete the disposable
development database and re-run the migration and seeder; never do this against a database that
contains data you care about.
