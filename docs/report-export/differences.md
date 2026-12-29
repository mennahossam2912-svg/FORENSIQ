# Core table differences: described design vs. implementation

This document records every intentional difference between the **14 core domain tables** as
described in the project report scope and the schema that was actually implemented in
`InitialCreate` / `schema.sql`.

The report description is a logical data dictionary (for example "CaseID", "Status", "FilePath",
"Hash"). The implementation follows the phase-2 conventions: `Id` primary keys, `...Id` foreign
keys, `...AtUtc` timestamps in `datetime2(3)`, bounded `nvarchar(n)` text, string enums with CHECK
constraints, and no column that is only a synonym of another. Differences below are therefore
grouped as:

- **Renamed** — the same concept under a different column name.
- **Retyped** — same concept, different SQL type or precision.
- **Added** — a column not in the described table.
- **Removed/moved** — a described field that now lives elsewhere or was deliberately dropped.
- **Structural** — key, uniqueness or relationship change.

No core table was dropped. No core relationship was removed. Every added column is used by the
product scope (authentication, authorization, lifecycle, audit, concurrency or provenance); none
exists only to inflate the schema.

## Cross-cutting differences

| Area | Described design | Implemented | Reason |
|---|---|---|---|
| Identifier names | `UserID`, `CaseID`, `EvidenceID`, `FindingID`, ... | `Id`, `UserId`, `CaseId`, `EvidenceId`, `ForensicFindingId`, ... | C#/EF Core convention; consistent JSON DTOs. |
| Timestamps | `CreatedDate`, `UploadDate`, `Timestamp` (`datetime`) | `CreatedAtUtc`, `UploadedAtUtc`, `OccurredAtUtc` (`datetime2(3)`) | Explicit UTC and millisecond precision; avoids `datetime` rounding. |
| Free text | `VARCHAR`/`TEXT` | `nvarchar(n)` with a documented maximum, `nvarchar(max)` only for note/JSON bodies | Length limits, Unicode, validation parity with FluentValidation. |
| Enumerations | `VARCHAR` status strings | String enums **plus** named CHECK constraints (for example `CK_Cases_Status`) | Invalid values rejected by the database, not only by the API. |
| Scores | `DECIMAL`/`FLOAT` percentages | `int` 0–100 with CHECK constraints (`RiskScore`, `AiConfidence`, `AiScore`) | Deterministic, exactly equal to the UI/report contract; no floating-point drift. |
| Concurrency | Not described | `rowversion` on `Cases`, `Investigations`, `ForensicFindings`, `Reports` | Safe concurrent edits; 409 on stale writes. |
| Soft delete | Not described | `IsDeleted`/`DeletedAtUtc` on `Cases`, `Evidence`; `IsDeleted`/`DeletedAtUtc` on `Workspaces` | History and custody must survive; no destructive deletes. |
| User references | Cascade implied | Every FK to `Users` is `NO ACTION` | Deleting a user must never erase case/finding/audit history. |
| Append-only | Described as a rule | `TR_AuditLogs_AppendOnly` and `TR_EvidenceCustodyLog_AppendOnly` triggers | Rule enforced in the database, not just in code. |

## 1. Users

**Renamed:** none.

**Added:**

| Column | Type | Purpose |
|---|---|---|
| `IsEmailVerified` | `bit` | Verification gate |
| `EmailVerifiedAtUtc` | `datetime2(3)` | Verification audit |
| `IsActive` | `bit` | Account disable without deleting history |
| `AccessFailedCount` | `int` | Lockout/backoff |
| `LockoutEndUtc` | `datetime2(3)` | Lockout window |
| `LastLoginAtUtc` | `datetime2(3)` | Account activity display |
| `UpdatedAtUtc` | `datetime2(3)` | Standard audit column |

**Retyped:** `PasswordHash` is `nvarchar(512)` (PBKDF2 hash, never plaintext); `Email` is
`nvarchar(320)` and uniquely indexed.

**Removed/moved:** there is no global `Role` column. Roles are workspace-scoped in
`WorkspaceMembers.Role`, so one person can be a Supervisor in one workspace and an Investigator in
another. The described per-user role is therefore represented by a relationship, not a column.

## 2. Cases

**Renamed:**

| Described | Implemented |
|---|---|
| `CaseID` | `Id` |
| `Status` | `CaseStatus` |
| `CasePriority` | `Priority` (amendment spelling) |
| `CreatedDate` | `CreatedAtUtc` |

**Added:**

| Column | Type | Purpose |
|---|---|---|
| `WorkspaceId` | `int` | Tenant boundary |
| `Description` | `nvarchar(4000)` | Case narrative |
| `ReferenceNumber` | `nvarchar(64)` | External reference, unique per workspace when present |
| `Tags` | `nvarchar(500)` | JSON array, `ISJSON` CHECK |
| `CreatedByUserId` | `int` | Ownership/audit |
| `UpdatedAtUtc` | `datetime2(3)` | Standard audit column |
| `ClosedAtUtc` | `datetime2(3)` | Closure timestamp |
| `IsDeleted`, `DeletedAtUtc` | `bit`, `datetime2(3)` | Soft delete |
| `RowVersion` | `rowversion` | Concurrency |

**Retyped/constrained:** `CaseNumber` is `nvarchar(500)`; `CaseStatus` is a string enum with the
values `Open, InProgress, UnderReview, Closed, Archived`; `Priority` is
`Low, Medium, High, Critical` with database default `Medium`.

**Renamed enum value:** the described `PendingReview` state is implemented as `UnderReview`. The
UI maps `Closed` to the label "Completed"; the stored value remains `Closed`.

**Structural:** unique `CaseNumber` per workspace; partial unique `ReferenceNumber` per workspace
(`UX_Cases_WorkspaceId_ReferenceNumber`); search index on `Title`.

## 3. CaseAssignments

**Renamed:**

| Described | Implemented |
|---|---|
| `AssignmentID` | `Id` |
| `AssignedDate` | `AssignedAtUtc` |

**Added:** `AssignedByUserId` (`int`), `RevokedAtUtc` (`datetime2(3)`), `Notes` (`nvarchar(1000)`).

**Structural:** the described composite key (`CaseID`, `InvestigatorID`) is replaced by an
`int IDENTITY` primary key plus a **unique constraint** on (`CaseId`, `InvestigatorId`). A
revoked assignment keeps its row for history instead of being deleted.

## 4. Evidence

**Renamed:**

| Described | Implemented |
|---|---|
| `EvidenceID` | `Id` |
| `FileName` (client upload name) | `FileName` (sanitized display name) |
| `FilePath` | `StoragePath` plus `StorageName` |
| `FileSize` | `SizeBytes` |
| `Hash` | `IntegrityHash` |
| `UploadDate` | `UploadedAtUtc` |

**Added:**

| Column | Type | Purpose |
|---|---|---|
| `Description` | `nvarchar(1000)` | Investigator context (amendment) |
| `StorageName` | `nvarchar(255)` | Random on-disk name; never the client name |
| `ContentType` | `nvarchar(100)` | Declared type, for display only |
| `EvidenceType` | `nvarchar(32)` | Memory image / other evidence |
| `EvidenceStatus` | `nvarchar(32)` | Lifecycle state |
| `HashAlgorithm` | `nvarchar(20)` | `SHA-256` |
| `VerifiedAtUtc` | `datetime2(3)` | Integrity verification time |
| `RawDumpDeletedAtUtc` | `datetime2(3)` | Deletion attempt time |
| `RawDumpDeletionOutcome` | `nvarchar(32)` | NotRequested / Succeeded / Failed / Unsupported |
| `RawDumpDeletionMethod` | `nvarchar(100)` | Actual mechanism used |
| `RawDumpDeletionVerification` | `nvarchar(500)` | Honest verification note |
| `IsDeleted`, `DeletedAtUtc` | `bit`, `datetime2(3)` | Soft delete |
| `CreatedAtUtc`, `UpdatedAtUtc` | `datetime2(3)` | Standard audit columns |

**Retyped:** `SizeBytes` is `bigint`; `IntegrityHash` is `nvarchar(64)` (hex SHA-256). The client
file name is never used to build a path: `StorageName` is the only disk name, which is why the
described single "FilePath" became `StoragePath` + `StorageName`.

## 5. AnalysisRuns

**Renamed:**

| Described | Implemented |
|---|---|
| `RunID` | `Id` |
| `Status` | `AnalysisRunStatus` |
| `StartTime` | `StartedAtUtc` |
| `EndTime` | `CompletedAtUtc` |

**Added:** `AttemptNumber`, `VolatilityToolName`, `VolatilityToolVersion`,
`NormalizedSchemaVersion`, `CorrelationId`, `DeterministicScore`, `AiBlendedScore`,
`CurrentStage`, `FailureReason`, `RawDumpDeletionAttemptedAtUtc`, `RawDumpDeletionOutcome`,
`RawDumpDeletionMethod`, `RawDumpDeletionVerification`, `CreatedAtUtc`, `UpdatedAtUtc`.

**Retyped:** scores are `int` (0–100, CHECK) rather than decimals; timestamps are
`datetime2(3)` nullable.

**Renamed enum value:** `PartiallyCompleted` is implemented as `CompletedWithWarnings`. The
`CurrentStage` column and `AnalysisStageEvents` table replace an implied stored percentage: progress
is derived from stage rows, never stored as a number that can drift.

## 6. AnalysisOutputs

**Renamed:**

| Described | Implemented |
|---|---|
| `OutputID` | `Id` |
| `RunID` | `AnalysisRunId` |
| `OutputType` | `OutputFormat` |
| `FilePath` | `StoragePath` |

**Added:** `SchemaVersion`, `Sha256`, `SizeBytes`, `IsRetained`, `AiResponseReference`,
`GeneratedAtUtc`, `CreatedAtUtc`.

**Structural:** output **content** is not stored in a database column. The file lives in evidence
storage; the table stores its path, hash, size and schema version. This keeps large Volatility
output out of SQL Server and makes retention verifiable.

## 7. Investigations

**Renamed:**

| Described | Implemented |
|---|---|
| `InvestigationID` | `Id` |
| `CaseID` | `CaseId` |

**Added:** `Summary` (`nvarchar(4000)`), `InvestigationStatus` (string enum), `CreatedByUserId`,
`StartedAtUtc`, `ClosedAtUtc`, `CreatedAtUtc`, `UpdatedAtUtc`, `RowVersion`.

**Structural:** one investigation per case (unique `CaseId`), and concurrency protection via
`rowversion`.

## 8. InvestigationNotes

**Renamed:**

| Described | Implemented |
|---|---|
| `NoteID` | `Id` |
| `InvestigationID` | `InvestigationId` |
| `AuthorID` | `AuthorUserId` |

**Added:** `UpdatedAtUtc`; `CreatedAtUtc` replaces the described note timestamp.

**Retyped:** `Content` is `nvarchar(max)` because notes are free text. Author and timestamps are
always server-set; the API never accepts them from the client.

## 9. ForensicFindings

**Renamed:**

| Described | Implemented |
|---|---|
| `FindingID` | `Id` |
| `Score` (single) | `RiskScore` (deterministic) plus `AiScore` / `AiConfidence` |
| `Status` | `VerificationStatus` |

**Added:** `InvestigationId`, `AnalysisRunId` (nullable), `Category`, `AttackTechniqueId`,
`AttackTactic`, `ScoreBreakdownJson`, `ProvenanceJson`, `DeduplicationKey`, `CreatedByUserId`,
`VerifiedByUserId`, `VerifiedAtUtc`, `VerificationNote`, `CreatedAtUtc`, `UpdatedAtUtc`,
`RowVersion`.

**Retyped:** all three score fields are `int` 0–100 with CHECK constraints; `Severity` and
`VerificationStatus` are string enums. AI never sets `VerificationStatus = Confirmed`; only a human
verification action does.

**Structural:** an optional filtered unique index (`AnalysisRunId`, `DeduplicationKey`) prevents the
same AI/rule finding from being inserted twice for one run.

## 10. FindingEvidence

**Renamed:**

| Described | Implemented |
|---|---|
| `FindingID` | `ForensicFindingId` |
| `EvidenceID` | `EvidenceId` |

**Added:** surrogate `Id` primary key, `ArtifactReference` (`nvarchar(200)`), `CreatedAtUtc`.

**Structural:** the described composite (`FindingID`, `EvidenceID`) key is replaced by an
`int IDENTITY` key plus a unique constraint on the pair. `ArtifactReference` records **which**
normalized artifact (for example `proc-4120`) supports the finding, so the link is evidence-backed
rather than a bare many-to-many row.

## 11. Timelines

**Renamed:** `TimelineID` → `Id`.

**Added:** `Version`, `CreatedByUserId` (nullable), `GeneratedAtUtc`, `CreatedAtUtc`, `UpdatedAtUtc`.

**Structural:** one timeline per investigation (unique `InvestigationId`). Regeneration creates a
new version value rather than mutating historical meaning.

## 12. TimelineEvents

**Renamed:**

| Described | Implemented |
|---|---|
| `EventID` | `Id` |
| `TimelineID` | `TimelineId` |
| `Timestamp` | `OccurredAtUtc` |
| `EventType` | `TimelineEventType` |
| `Description` | `Description` (kept) plus `Title` |

**Added:** `ForensicFindingId` (nullable link), `IsSuspicious`, `AttackTechniqueId`,
`EvidenceReference`, `SortOrder`, `CreatedAtUtc`.

**Retyped:** `Id` is `bigint IDENTITY` (high-volume table); timestamps are `datetime2(3)`.

## 13. Reports

**Renamed:**

| Described | Implemented |
|---|---|
| `ReportID` | `Id` |
| `Type` | `ReportType` |
| `Status` | `ReportStatus` |
| `GeneratedBy` | `GeneratedByUserId` |

**Added:** `Title`, `GeneratedAtUtc`, `ReviewedByUserId`, `ReviewedAtUtc`, `ReviewNote`,
`LatestVersionNumber`, `CreatedAtUtc`, `UpdatedAtUtc`, `RowVersion`.

**Structural:** `Reports` is the aggregate only. The generated PDF bytes/hash/snapshot live in the
supporting `ReportVersions` table, because regeneration must create a new immutable version rather
than overwrite a report. This is the main difference from a single described reports table.

## 14. ReportFindings

**Renamed:**

| Described | Implemented |
|---|---|
| `ReportID` | `ReportVersionId` |
| `FindingID` | `ForensicFindingId` |

**Added:** surrogate `Id`, `IsIncluded` (`bit`), `CreatedAtUtc`.

**Structural:** the described `(ReportID, FindingID)` link is implemented against a **report
version**, not the report aggregate, so the set of included/excluded findings is immutable per
generated version. `IsIncluded = 0` records an explicit exclusion decision instead of silently
omitting the finding.

## Implemented column counts (verified from the applied schema)

| Core table | Implemented columns |
|---|---:|
| Users | 12 |
| Cases | 17 |
| CaseAssignments | 7 |
| Evidence | 23 |
| AnalysisRuns | 21 |
| AnalysisOutputs | 11 |
| Investigations | 11 |
| InvestigationNotes | 6 |
| ForensicFindings | 23 |
| FindingEvidence | 5 |
| Timelines | 7 |
| TimelineEvents | 12 |
| Reports | 14 |
| ReportFindings | 5 |

The count is exact (`sys.columns` on the migrated database). The described design was a logical
field list rather than a fixed physical column count, so no "removed columns" total is claimed.
Every difference above is also recorded in [`../ASSUMPTIONS.md`](../ASSUMPTIONS.md) items 36–45;
this document is the per-table expansion required for the report.
