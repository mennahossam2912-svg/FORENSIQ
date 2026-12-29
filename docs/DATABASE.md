# Database

Status: **Phase 5 backend; schema unchanged from Phase 2**. SQL Server 2022 / EF Core 8, one initial
migration, 33 application tables plus `__EFMigrationsHistory`. The authoritative relationship list is
`docs/erd.md`; the model and the ERD document are kept in sync by
`tests/ForensIQ.Tests/Database/ErdDocumentationTests.cs`. Phase 5 added navigation properties only to
make generated custody/upload keys valid in one unit of work; no column, index or migration changed.

## Design rules

- **SQL Server only.** The provider is `Microsoft.EntityFrameworkCore.SqlServer`; `AppDbContext`
  registers SQL Server and there is no provider abstraction or in-memory "production" path.
- **No implicit migrations.** Neither API startup nor the seeder calls `Migrate()` unless the seeder
  is explicitly given `--migrate`. Production applies `database/forensiq-schema.sql` under change
  control; the API only reads and writes data.
- **One `IEntityTypeConfiguration<T>` per entity** in `Persistence/Configurations`. Entities never
  leak to the API boundary; the API uses DTOs (Phase 4+).
- **Enums are strings.** Every enum column is `nvarchar` with a named `CHECK` constraint generated
  from the C# enum names (`SqlConstraint.EnumIn<T>`). The database is self-describing and rejects
  values the code does not know, including the retired `PendingReview` and `PartiallyCompleted`.
- **Keys.** `int IDENTITY` for aggregates, `bigint IDENTITY` for high-volume/append-only tables
  (`AuditLogs`, `EvidenceCustodyLog`, `TimelineEvents`, `NormalizedArtifacts`).
- **Timestamps.** All dates are `datetime2(3)` and UTC. Audit-style columns keep the `...AtUtc`
  suffix and a global value converter normalises `DateTime` kinds.
- **Concurrency.** `rowversion` on `Cases`, `Investigations`, `ForensicFindings` and `Reports`.
- **Soft delete.** `Cases`, `Evidence` and `Workspaces` carry `IsDeleted`/`DeletedAtUtc`; global
  query filters hide soft-deleted cases and evidence from normal reads.
- **Foreign keys.** Every FK has an explicit constraint name. References to `Users` are `NO ACTION`
  (`DeleteBehavior.Restrict`) so forensic history can never be removed with an account. Delete
  rules cascade only along the case-owned hierarchy; cross-aggregate links are `NO ACTION` to avoid
  SQL Server multiple-cascade-path conflicts.

## Tables (33)

Identity and tenancy:

| Table | Notes |
|---|---|
| `Users` | Account, PBKDF2 hash, lockout, last login. No global role. |
| `UserTokens` | Single-use hashed email-verification and password-reset tokens. |
| `RefreshTokens` | Rotating hashed refresh-token families with reuse detection. |
| `Workspaces` | Personal/team tenant boundary, soft delete. |
| `WorkspaceMembers` | User role per workspace (`Supervisor`/`Investigator`). |
| `WorkspaceInvitations` | Single-use, expiring, hashed invitations. |
| `Notifications` | In-app notifications with `Type`, `TargetType`, `TargetId`, read state. |
| `AuditLogs` | Append-only audit trail, `bigint`, trigger-protected. |
| `JobRecords` | Durable jobs with lease, retry and dead-letter state. |

Cases and evidence:

| Table | Notes |
|---|---|
| `Cases` | Status, priority, reference number, JSON tags, soft delete, rowversion. |
| `CaseAssignments` | Investigator assignments; unique per case/investigator. |
| `Evidence` | Sanitized file name, description, SHA-256, random storage name, raw-dump deletion audit. |
| `EvidenceCustodyLog` | Append-only chain of custody, `bigint`, trigger-protected. |
| `UploadSessions` | Resumable chunked upload state. |

Analysis:

| Table | Notes |
|---|---|
| `AnalysisRuns` | One Volatility attempt per evidence item, current stage, deletion outcome, scores. |
| `PluginRuns` | Per-plugin status, exit code, timing, row count, error. |
| `AnalysisStageEvents` | History of the five stages; unique `(AnalysisRunId, Stage)`. |
| `AnalysisOutputs` | Retained Volatility/normalized files and their SHA-256. |
| `NormalizedArtifacts` | Normalized process/network/module rows, `bigint`, JSON payload. |

Investigation:

| Table | Notes |
|---|---|
| `Investigations` | Exactly one per case, rowversion. |
| `InvestigationNotes` | Notes attached to an investigation. |
| `ForensicFindings` | Severity, deterministic/AI scores, verification state, rowversion. |
| `FindingEvidence` | Finding ↔ evidence junction with artifact reference. |
| `ScoreVersions` | Immutable, explainable score history. |
| `IocItems` | Indicators of compromise, unique per investigation/type/value. |
| `Timelines` | One timeline per investigation. |
| `TimelineEvents` | Ordered events, `bigint`, optional finding link. |

Reporting and AI:

| Table | Notes |
|---|---|
| `Reports` | Report aggregate, review state, latest version number, rowversion. |
| `ReportVersions` | Immutable generated PDF versions with SHA-256. |
| `ReportFindings` | Findings included in/excluded from a report version. |
| `AiConversations` | AI chat scoped to a case and investigation. |
| `AiMessages` | Ordered messages with content hash and evidence references. |
| `AiOutboxRequests` | Durable exactly-once AI submission outbox with idempotency key. |

`__EFMigrationsHistory` is EF Core bookkeeping, not an application table. On SQL Server 2022 a
fresh database therefore reports **34 rows in `sys.tables`** (33 + history).

## Amendment columns and indexes

| Object | Definition |
|---|---|
| `Cases.Priority` | `nvarchar(20) NOT NULL DEFAULT 'Medium'`, CHECK in `Low, Medium, High, Critical`. |
| `Cases.ReferenceNumber` | `nvarchar(64) NULL`, unique per workspace only where not null. |
| `Cases.Tags` | `nvarchar(500) NULL`, CHECK `Tags IS NULL OR ISJSON(Tags) = 1`. |
| `Evidence.Description` | `nvarchar(1000) NULL`. |
| `Evidence.FileName` | Sanitized client display name; `nvarchar(512) NOT NULL`. The only on-disk name is the random `StorageName`. |
| `AnalysisRuns.CurrentStage` | `nvarchar(50) NULL`: `EvidenceValidation`, `VolatilityAnalysis`, `ArtifactExtraction`, `ResultNormalization`, `Completion`. |
| `Notifications.Type` | `nvarchar(40) NOT NULL`, CHECK against `NotificationType`. |
| `UX_Cases_WorkspaceId_ReferenceNumber` | Unique filtered index, `[ReferenceNumber] IS NOT NULL`. |
| `IX_Cases_Title` | Case list/global search prefix lookup. |
| `IX_Evidence_FileName` | Evidence search prefix lookup. |
| `UX_AnalysisStageEvents_AnalysisRunId_Stage` | One row per stage per run. |

EF Core doubles `nvarchar(n)` in `max_length` metadata (bytes, not characters): `ReferenceNumber`
reports 128, `Tags` 1000 and `Priority` 40 bytes for 64/500/20 characters. The application limits are
the character values in the table above.

`Tags` cardinality (at most 10 tags, each at most 30 characters) and the `ReferenceNumber` format are
enforced by Phase 4 request validation. SQL Server only enforces that `Tags` is valid JSON, because a
portable CHECK constraint cannot count JSON array elements.

## Append-only tables

`AuditLogs` and `EvidenceCustodyLog` have `AFTER UPDATE, DELETE` triggers that raise error 51000 and
roll the statement back. The API never issues updates or deletes for them; the triggers make the rule
true for ad-hoc SQL as well. `AnalysisStageEvents` is **not** append-only: stage rows are updated as a
run advances so the Analysis Status screen shows real start/end times and errors. It is operational
history, not a security audit log.

## Search support and limitations

The prototype supports **indexed prefix search** only:

- `Cases.Title` via `IX_Cases_Title`
- `Cases.ReferenceNumber` via the filtered unique index
- `Evidence.FileName` via `IX_Evidence_FileName`
- `Evidence.IntegrityHash` via `IX_Evidence_IntegrityHash`
- `Cases` list filtering via `IX_Cases_WorkspaceId_CaseStatus_UpdatedAtUtc` and `IX_Cases_UpdatedAtUtc`

Queries use `LIKE 'term%'` and the default case-insensitive collation. The evidence list also accepts
an exact numeric `Evidence.Id` in `search` and an exact `EvidenceType` filter. There is **no full-text
catalog** and no trigram index, so infix/substring matching and fuzzy search are out of scope. Large
result sets must be paginated (hard maximum 100 per page).

## Raw memory dump deletion

The raw dump is hostile input. Phase 5 added the explicit authorised
`POST /api/v1/evidence/{evidenceId}/raw-dump/deletion` operation and a sweep safety net; the Phase 6
terminal `finally` block will call the same `RawDumpDeletionService`. Metadata soft delete is a
different operation and never destroys bytes implicitly. Database fields record what actually
happened:

- `Evidence.RawDumpDeletionOutcome` and `AnalysisRuns.RawDumpDeletionOutcome`:
  `NotRequested`, `Succeeded`, `Failed`, `NotSupported`. Phase 5 writes `Succeeded` for a verified
  file-system deletion and also for an idempotent no-file case; the verification text distinguishes
  them. A provider error remains `Failed`; no failure is reported as success.
- `RawDumpDeletionMethod` is `FileSystem.Delete` or `FileSystem.Missing`.
  `RawDumpDeletionVerification` records the mechanism and evidence of the result, never a claim of
  secure overwrite. Commodity storage cannot guarantee physical erasure.
- `RawDumpDeletedAtUtc` / `RawDumpDeletionAttemptedAtUtc` record time. `CustodyAction.RawDumpDeleted`
  and an audit row are appended with the trigger, method and verification.
- The `Evidence` metadata row, hash and custody log remain after the bytes are gone. The sweep also
  expires stale upload sessions and removes their partial bytes; those cleanup failures are logged and
  do not become a false success.
- The Phase 6 `finally` path is **not wired yet**; `RawDumpDeletionService` is ready for it and the sweep
  already covers orphaned terminal runs.

`docs/EVIDENCE_LIFECYCLE.md` defines how these values map to UI labels and copy.

## Migrations

One migration exists:

- `src/ForensIQ.Infrastructure/Persistence/Migrations/20261212005504_InitialCreate.cs` (+ Designer)
- `src/ForensIQ.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs`
- `database/forensiq-schema.sql` — idempotent deployment script generated from the migration.

The trigger SQL is part of the migration, so applying it produces the append-only guards. The
migration was regenerated (not superseded) while it had only ever been applied to the disposable
`ForensIQ_Design` LocalDB database.

### Apply to a local SQL Server

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=ForensIQ_Dev;Trusted_Connection=True;TrustServerCertificate=True'
dotnet build src/ForensIQ.Infrastructure/ForensIQ.Infrastructure.csproj -c Debug
dotnet ef database update --project src/ForensIQ.Infrastructure --startup-project src/ForensIQ.Infrastructure --no-build
```

`dotnet ef` builds the Debug configuration. Rebuild before adding a migration, then use `--no-build`
so the tool does not silently use stale binaries. Regenerate the deployment script after every model
change:

```powershell
dotnet ef migrations script --idempotent --project src/ForensIQ.Infrastructure --startup-project src/ForensIQ.Infrastructure --no-build -o database/forensiq-schema.sql
```

`AppDbContextFactory` reads `ConnectionStrings__DefaultConnection` from the environment; no
connection string or password is embedded in source.

Apply the generated script with `sqlcmd -I` (quoted identifiers on) because the filtered indexes
require that session setting:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -I -d ForensIQ_Dev -i database/forensiq-schema.sql -b
```

The script was applied twice to a fresh LocalDB database during the Phase 2 gate: first run created
34 `sys.tables` (33 application tables + history), 61 foreign keys, 62 CHECK constraints and 2
triggers; the second run was a no-op. The triggers are created through `EXEC(N'CREATE TRIGGER ...')`
so the idempotent script can guard them with `IF NOT EXISTS`.

### Demo seed data (fake, development only)

`ForensIQ.Seeder` is a separate console project. It is idempotent, never runs from API startup,
requires `--migrate` before it will create schema, and refuses `Production` unless `--allow-production`
is passed.

```powershell
$env:Storage__RootPath = "$PWD\storage"
dotnet run --project src/ForensIQ.Seeder -- --migrate --connection "Server=(localdb)\MSSQLLocalDB;Database=ForensIQ_Dev;Trusted_Connection=True;TrustServerCertificate=True"
```

Demo accounts (fake): `supervisor@forensiq.local`, `investigator@forensiq.local`,
`analyst@forensiq.local`, password `ForensIQ!Demo2026`. Seed data covers all five case statuses, all
four priorities, every evidence lifecycle state, one `Failed` run, one `CompletedWithWarnings` run,
and read plus unread notifications. Evidence rows are metadata plus synthetic hashes; no real memory
image is stored. The seeder is never exposed through the API or UI.

## Verification status

- **Verified on SQL Server (LocalDB `v17.0.4025.3`)**: migration applies, 34 `sys.tables`, 61 FKs,
  2 triggers, CHECK constraints, filtered unique index, cascade and restrict behaviour, append-only
  triggers, seeder idempotency. Tests: `tests/ForensIQ.Tests/Database/`.
- **Not verified on this machine**: Docker/Testcontainers and Compose, because Docker is unavailable.
  Those tests are opt-in with `FORENSIQ_DOCKER_TESTS=1`.
