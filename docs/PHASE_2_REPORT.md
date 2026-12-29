# Phase 2 report — database schema, seed data and stored UI design

Status: **complete pending approval**. Phase 2 wrote **no frontend code**. The React application
remains Phase 8 work; Phase 2 stored the binding UI design specification and the Stitch export
contract.

## 1. Delivered

### 1.1 Schema (33 application tables)

Full SQL Server model with one `IEntityTypeConfiguration<T>` per entity:

- Identity/tenancy: `Users`, `UserTokens`, `RefreshTokens`, `Workspaces`, `WorkspaceMembers`,
  `WorkspaceInvitations`, `Notifications`, `AuditLogs`, `JobRecords`.
- Cases/evidence: `Cases`, `CaseAssignments`, `Evidence`, `EvidenceCustodyLog`, `UploadSessions`.
- Analysis: `AnalysisRuns`, `PluginRuns`, `AnalysisStageEvents`, `AnalysisOutputs`,
  `NormalizedArtifacts`.
- Investigation: `Investigations`, `InvestigationNotes`, `ForensicFindings`, `FindingEvidence`,
  `ScoreVersions`, `IocItems`, `Timelines`, `TimelineEvents`.
- Reporting/AI: `Reports`, `ReportVersions`, `ReportFindings`, `AiConversations`, `AiMessages`,
  `AiOutboxRequests`.

On SQL Server 2022 a fresh database reports 34 `sys.tables` (33 + `__EFMigrationsHistory`), 61
foreign keys, 62 CHECK constraints and 2 append-only triggers.

Phase 2 amendment implemented:

| Item | Implementation |
|---|---|
| `Cases.Priority` | `nvarchar(20) NOT NULL DEFAULT 'Medium'`, CHECK `Low/Medium/High/Critical`. |
| `Cases.ReferenceNumber` | `nvarchar(64) NULL`, filtered unique index per workspace. |
| `Cases.Tags` | `nvarchar(500) NULL`, CHECK `ISJSON(Tags) = 1`. |
| `Evidence.Description` | `nvarchar(1000) NULL`. |
| `AnalysisRuns.CurrentStage` | `nvarchar(50) NULL`, five-stage CHECK. |
| `AnalysisStageEvents` | New history table with real timestamps/errors; unique `(AnalysisRunId, Stage)`. |
| `Notifications` | `Type`, `TargetType`, `TargetId`, `IsRead`, `CreatedAtUtc`, `UserId` NO ACTION. |
| Search indexes | `IX_Cases_Title`, `IX_Cases_WorkspaceId_ReferenceNumber` (filtered unique), `IX_Evidence_FileName`. |
| Status/run enums | `UnderReview` replaces `PendingReview`; `CompletedWithWarnings` replaces `PartiallyCompleted`. |

The append-only trigger SQL for `AuditLogs` and `EvidenceCustodyLog` is part of the initial migration.

### 1.2 Migration and deployment script

- `src/ForensIQ.Infrastructure/Persistence/Migrations/20261212005504_InitialCreate.cs` (106,636 bytes)
- `..._InitialCreate.Designer.cs`
- `AppDbContextModelSnapshot.cs`
- `database/forensiq-schema.sql` — regenerated idempotent script, 63,103 bytes, includes
  `AnalysisStageEvents`, the amendment columns, the filtered index and both triggers.

The script was applied twice to a fresh LocalDB database during the gate with `sqlcmd -I` (quoted
identifiers on, required by the filtered indexes). The first run produced 34 `sys.tables`, 61 foreign
keys, 62 CHECK constraints and 2 triggers; the second run was a no-op. Triggers are created through
`EXEC(N'CREATE TRIGGER ...')` so the idempotent `IF NOT EXISTS` wrapper is valid SQL.

The single `InitialCreate` migration was regenerated (not superseded) because it had only ever been
applied to the disposable `ForensIQ_Design` LocalDB database.

### 1.3 Seed data (fake, development-only)

`src/ForensIQ.Seeder` is a separate console project, never referenced by the API, idempotent, and
requires an explicit `--migrate`. It refuses to run in Production without `--allow-production`.

Verified seed content: 3 users, 6 cases covering all 5 statuses and all 4 priorities, 11 evidence rows
covering every evidence lifecycle state, 7 analysis runs including one `Failed` and one
`CompletedWithWarnings`, 35 stage events, 5 notifications (3 unread / 2 read) and 1 report. Evidence
rows are metadata with synthetic hashes; only a small normalized JSON file and a demo PDF are written.

Demo accounts (fake): `supervisor@forensiq.local`, `investigator@forensiq.local`,
`analyst@forensiq.local`, password `ForensIQ!Demo2026`.

```powershell
$env:Storage__RootPath = "$PWD\storage"
dotnet run --project src/ForensIQ.Seeder -- --migrate --connection "Server=(localdb)\MSSQLLocalDB;Database=ForensIQ_Dev;Trusted_Connection=True;TrustServerCertificate=True"
```

### 1.4 Stored UI design (documentation only)

- `docs/UI_DESIGN_SPEC.md` — the approved UI specification reproduced verbatim between the
  BEGIN/END markers.
- `design/stitch/README.md` — the 16-screen file contract (`01-landing` … `16-components`, `-light`
  variants), export rules and the honesty/security override rule.
- `docs/ASSUMPTIONS.md` — Phase 2 schema reconciliation (items 36–46) and UI source-of-truth decisions
  (items 47–53).
- `docs/IMPLEMENTATION_AUDIT.md` — Phase 8 plan updated with the component-first build order, real
  analysis-status rules, honesty checks and visual-verification definition of done.

### 1.5 Documentation

- `docs/erd.md` — 33 tables, 61 named foreign keys with delete behaviour, search indexes and a Mermaid
  relationship diagram. Machine-checked by tests.
- `docs/DATABASE.md` — rewritten for Phase 2: design rules, table groups, amendment columns, indexes,
  append-only semantics, search limitations, raw-dump deletion fields, migration/seed commands and
  verification status.
- `docs/EVIDENCE_LIFECYCLE.md` — stored evidence/run states mapped to the five UI labels plus honest
  `Uploading`/`Deleted`/`Cancelled` states, and truthful raw-dump deletion copy.

## 2. Test evidence

Commands run on the authoring machine (LocalDB `v17.0.4025.3`, .NET SDK 10.0.301 targeting
`net8.0`, runtime 8.0.34):

| Check | Command | Result |
|---|---|---|
| Release build | `dotnet build ForensIQ.sln -c Release` | **0 warnings, 0 errors** |
| Release tests with SQL Server | `dotnet test ForensIQ.sln -c Release --no-build` with `FORENSIQ_TEST_SQLSERVER_CONNECTION` set | **55 passed, 0 failed, 0 skipped** (6 s) |
| Debug tests without SQL Server | `dotnet test ForensIQ.sln -c Debug --no-build` | **55 passed, 0 failed, 0 skipped** (integration tests no-op) |
| Format | `dotnet format ForensIQ.sln --verify-no-changes` | **clean** (after removing a stray BOM from `ForensIQ.Seeder/Program.cs`) |
| Vulnerable packages | `dotnet list ForensIQ.sln package --vulnerable --include-transitive` | **all projects clean** after pinning test-only `SSH.NET` 2026.0.1 (see below) |

The 55 tests include the original 38 Phase 1 tests, 9 model/schema tests, 2 ERD parity tests, 5 SQL
Server integration tests and 1 Docker-guarded Testcontainers test.

SQL Server integration tests actually executed against disposable LocalDB databases:

1. migration applies, one migration, 34 tables, 61 FKs, 62 CHECK constraints, 2 triggers, documented
   indexes and the filtered unique index;
2. append-only triggers reject UPDATE and DELETE on `AuditLogs` and `EvidenceCustodyLog` (error 51000);
3. workspace delete cascades through cases → evidence → runs → stage events, while deleting a user
   with history is rejected (error 547);
4. CHECK constraints reject invalid priority, retired `PendingReview`, blank case number and invalid
   JSON tags; duplicate reference numbers and duplicate stage rows are rejected; multiple NULL
   reference numbers are allowed;
5. the seeder is idempotent on a second run and produces the documented UI-state coverage;
6. applying `database/forensiq-schema.sql` twice to an empty LocalDB database produces the documented
   counts and is a no-op on the second run.

Security finding fixed during the gate: the test project inherited `SSH.NET` 2025.1.0 through
Testcontainers, carrying CVE-2026-48798 and CVE-2026-85756 (both High). A direct test-only pin to
`SSH.NET` 2026.0.1 removes both advisories; the vulnerable-package scan is now clean for all projects.
This package is test-only and not shipped in the API image.

## 3. Not verified

| Item | Reason |
|---|---|
| Docker/Testcontainers SQL Server migration | Docker is not installed on the authoring machine. The test is opt-in with `FORENSIQ_DOCKER_TESTS=1` and was a documented no-op. |
| `docker compose up` / image builds | Same Docker limitation, unchanged from Phase 1. |
| Frontend build, Vitest, Playwright, screenshots | No frontend code exists in Phase 2 by design. |
| Phase 3+ endpoints, auth flows, upload, analysis, AI, reports | Not in Phase 2 scope; no endpoint is claimed. |
| Stitch PNG/HTML exports | None supplied yet; only the naming contract and written spec are stored. |

## 4. Files changed in Phase 2

Schema and configuration:

- `src/ForensIQ.Core/Entities/*` (amendment properties and enum renames)
- `src/ForensIQ.Core/Enums/DomainEnums.cs`
- `src/ForensIQ.Infrastructure/Persistence/AppDbContext.cs`
- `src/ForensIQ.Infrastructure/Persistence/Configurations/*` (12 configuration files)
- `src/ForensIQ.Infrastructure/Persistence/Migrations/*` (single regenerated `InitialCreate`)
- `database/forensiq-schema.sql`

Seeder:

- `src/ForensIQ.Seeder/Program.cs`, `SeedRunner.cs`, `ForensIQ.Seeder.csproj`

Tests:

- `tests/ForensIQ.Tests/Database/SchemaModelTests.cs`
- `tests/ForensIQ.Tests/Database/ErdDocumentationTests.cs`
- `tests/ForensIQ.Tests/Database/TestDatabase.cs`
- `tests/ForensIQ.Tests/Database/SqlServerSchemaIntegrationTests.cs`
- `tests/ForensIQ.Tests/Database/SqlServerContainerTests.cs`
- `tests/ForensIQ.Tests/ForensIQ.Tests.csproj` (test-only `SSH.NET` pin)

Documentation:

- `docs/ASSUMPTIONS.md`, `docs/DATABASE.md`, `docs/erd.md`, `docs/EVIDENCE_LIFECYCLE.md`,
  `docs/UI_DESIGN_SPEC.md`, `docs/IMPLEMENTATION_AUDIT.md`, `docs/TRACEABILITY.md`,
  `docs/AUTHORIZATION_MATRIX.md`, `docs/DEPENDENCIES.md`, `docs/PHASE_2_REPORT.md`, `README.md`
- `design/stitch/README.md`

## 5. Gate checklist

- [x] 33-table model configured, single migration generated and applied to real SQL Server.
- [x] Amendment fields, enum values, lifecycle table, filtered index and search indexes present.
- [x] Append-only triggers verified against real SQL Server.
- [x] Cascade and user-restrict behaviour verified.
- [x] ERD document matches the model (test-enforced).
- [x] Seeder is fake, idempotent, non-production, and covers every UI state.
- [x] UI design spec stored verbatim; Stitch naming contract stored; no frontend code written.
- [x] Phase 2 assumptions and Phase 8 plan recorded.
- [x] Release build, tests, format and vulnerable-package scan clean.
- [x] Docker/Testcontainers/Compose and frontend explicitly reported as unverified.

**Awaiting approval to start Phase 3.**
