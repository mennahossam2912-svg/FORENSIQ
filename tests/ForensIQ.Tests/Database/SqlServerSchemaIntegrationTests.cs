using System.Globalization;
using FluentAssertions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using ForensIQ.Infrastructure.Storage;
using ForensIQ.Seeder;
using ForensIQ.Tests.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace ForensIQ.Tests.Database;

/// <summary>
/// Real SQL Server integration tests. They are skipped (no-op) unless
/// <c>FORENSIQ_TEST_SQLSERVER_CONNECTION</c> is set to a server where the test process can create and
/// drop databases, for example <c>Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True</c>.
/// </summary>
public sealed class SqlServerSchemaIntegrationTests
{
    private readonly ITestOutputHelper output;

    public SqlServerSchemaIntegrationTests(ITestOutputHelper output)
    {
        this.output = output;
    }

    [Fact]
    public async Task Migrations_create_the_documented_schema()
    {
        await using var database = await TestDatabase.CreateAsync();

        if (database is null)
        {
            output.WriteLine(
                "Skipped: set FORENSIQ_TEST_SQLSERVER_CONNECTION to run SQL Server integration tests.");
            return;
        }

        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        migrations.Should().ContainSingle();
        migrations[0].Should().EndWith("_InitialCreate", "the phase 2 amendment is folded into one initial migration");

        (await ScalarAsync(db, "SELECT COUNT(*) FROM sys.tables")).Should().Be(34);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM sys.foreign_keys")).Should().Be(61);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM sys.check_constraints")).Should().Be(62);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM __EFMigrationsHistory")).Should().Be(1);

        (await ScalarAsync(
            db,
            "SELECT COUNT(*) FROM sys.triggers WHERE name IN ('TR_AuditLogs_AppendOnly', 'TR_EvidenceCustodyLog_AppendOnly')"))
            .Should().Be(2);

        (await ScalarAsync(
            db,
            "SELECT COUNT(*) FROM sys.indexes WHERE name IN " +
            "('IX_Cases_Title', 'IX_Evidence_FileName', 'UX_AnalysisStageEvents_AnalysisRunId_Stage')"))
            .Should().Be(3);

        (await ScalarAsync(
            db,
            "SELECT COUNT(*) FROM sys.indexes WHERE name = 'UX_Cases_WorkspaceId_ReferenceNumber' " +
            "AND is_unique = 1 AND has_filter = 1 AND filter_definition = '([ReferenceNumber] IS NOT NULL)'"))
            .Should().Be(1);
    }

    [Fact]
    public async Task Append_only_triggers_reject_update_and_delete()
    {
        await using var database = await TestDatabase.CreateAsync();

        if (database is null)
        {
            output.WriteLine(
                "Skipped: set FORENSIQ_TEST_SQLSERVER_CONNECTION to run SQL Server integration tests.");
            return;
        }

        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        var graph = await SeedGraphAsync(db);

        await ExecuteAsync(
            db,
            "INSERT INTO AuditLogs (AuditAction, EntityType, CreatedAtUtc) VALUES ('CaseCreated', 'Case', SYSUTCDATETIME())");
        await ExecuteAsync(
            db,
            "INSERT INTO EvidenceCustodyLog (EvidenceId, CustodyAction, CreatedAtUtc) " +
            "VALUES ({0}, 'UploadCompleted', SYSUTCDATETIME())",
            graph.EvidenceId);

        await AssertSqlErrorAsync(
            db,
            "UPDATE AuditLogs SET EntityType = 'Tampered' WHERE EntityType = 'Case'",
            [51000]);
        await AssertSqlErrorAsync(
            db,
            "DELETE FROM AuditLogs WHERE EntityType = 'Case'",
            [51000]);
        await AssertSqlErrorAsync(
            db,
            "UPDATE EvidenceCustodyLog SET Details = 'Tampered' WHERE EvidenceId = {0}",
            [51000],
            graph.EvidenceId);
        await AssertSqlErrorAsync(
            db,
            "DELETE FROM EvidenceCustodyLog WHERE EvidenceId = {0}",
            [51000],
            graph.EvidenceId);
    }

    [Fact]
    public async Task Workspace_delete_cascades_but_user_delete_is_restricted()
    {
        await using var database = await TestDatabase.CreateAsync();

        if (database is null)
        {
            output.WriteLine(
                "Skipped: set FORENSIQ_TEST_SQLSERVER_CONNECTION to run SQL Server integration tests.");
            return;
        }

        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        var graph = await SeedGraphAsync(db);

        await AssertSqlErrorAsync(db, "DELETE FROM Users WHERE Id = {0}", [547], graph.UserId);

        await ExecuteAsync(db, "DELETE FROM Workspaces WHERE Id = {0}", graph.WorkspaceId);

        (await ScalarAsync(db, "SELECT COUNT(*) FROM Cases")).Should().Be(0);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM Evidence")).Should().Be(0);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM AnalysisRuns")).Should().Be(0);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM AnalysisStageEvents")).Should().Be(0);
    }

    [Fact]
    public async Task Constraints_and_indexes_reject_invalid_or_duplicate_data()
    {
        await using var database = await TestDatabase.CreateAsync();

        if (database is null)
        {
            output.WriteLine(
                "Skipped: set FORENSIQ_TEST_SQLSERVER_CONNECTION to run SQL Server integration tests.");
            return;
        }

        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        var graph = await SeedGraphAsync(db);

        // A second case without a reference number is allowed by the filtered unique index.
        await InsertCaseAsync(db, graph, "CASE-2", referenceNumber: null);

        // Duplicate non-null reference numbers inside one workspace are rejected.
        await ExecuteAsync(
            db,
            "UPDATE Cases SET ReferenceNumber = 'REF-1' WHERE Id = {0}",
            graph.CaseId);
        await AssertSqlErrorAsync(
            db,
            "INSERT INTO Cases (WorkspaceId, CaseNumber, Title, ReferenceNumber, CaseStatus, Priority, " +
            "CreatedByUserId, CreatedAtUtc, UpdatedAtUtc, IsDeleted) VALUES " +
            "({0}, 'CASE-3', 'Duplicate', 'REF-1', 'Open', 'Medium', {1}, SYSUTCDATETIME(), SYSUTCDATETIME(), 0)",
            [2601, 2627],
            graph.WorkspaceId,
            graph.UserId);

        // CHECK constraints reject unknown priorities, retired statuses, blank case numbers and bad JSON.
        await AssertSqlErrorAsync(db, "UPDATE Cases SET Priority = 'Bogus' WHERE Id = {0}", [547], graph.CaseId);
        await AssertSqlErrorAsync(db, "UPDATE Cases SET CaseStatus = 'PendingReview' WHERE Id = {0}", [547], graph.CaseId);
        await AssertSqlErrorAsync(db, "UPDATE Cases SET CaseNumber = '' WHERE Id = {0}", [547], graph.CaseId);
        await AssertSqlErrorAsync(db, "UPDATE Cases SET Tags = 'not-json' WHERE Id = {0}", [547], graph.CaseId);

        // Valid JSON tags are accepted.
        await ExecuteAsync(
            db,
            "UPDATE Cases SET Tags = '[\"valid\",\"json\"]' WHERE Id = {0}",
            graph.CaseId);

        // One row per analysis stage per run.
        await AssertSqlErrorAsync(
            db,
            "INSERT INTO AnalysisStageEvents (AnalysisRunId, Stage, StageStatus, CreatedAtUtc) " +
            "VALUES ({0}, 'EvidenceValidation', 'Running', SYSUTCDATETIME())",
            [2601, 2627],
            graph.RunId);
    }

    [Fact]
    public async Task Seeder_is_idempotent_and_covers_every_ui_state()
    {
        await using var database = await TestDatabase.CreateAsync();

        if (database is null)
        {
            output.WriteLine(
                "Skipped: set FORENSIQ_TEST_SQLSERVER_CONNECTION to run SQL Server integration tests.");
            return;
        }

        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        using var storageRoot = new TempDirectory();
        var storage = new LocalEvidenceStorage(storageRoot.Path);
        using var writer = new StringWriter(CultureInfo.InvariantCulture);

        (await SeedRunner.RunAsync(db, storage, writer, CancellationToken.None)).Should().Be(0);
        (await SeedRunner.RunAsync(db, storage, writer, CancellationToken.None)).Should().Be(0);

        writer.ToString().Should().Contain("already present");

        (await ScalarAsync(db, "SELECT COUNT(*) FROM Users")).Should().Be(3);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM Cases")).Should().Be(6);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM Evidence")).Should().Be(11);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM AnalysisRuns")).Should().Be(7);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM AnalysisStageEvents")).Should().Be(35);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM Notifications")).Should().Be(5);

        (await ScalarAsync(db, "SELECT COUNT(DISTINCT CaseStatus) FROM Cases")).Should().Be(5);
        (await ScalarAsync(db, "SELECT COUNT(DISTINCT Priority) FROM Cases")).Should().Be(4);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM AnalysisRuns WHERE AnalysisRunStatus = 'Failed'")).Should().Be(1);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM AnalysisRuns WHERE AnalysisRunStatus = 'CompletedWithWarnings'"))
            .Should().BeGreaterThanOrEqualTo(1);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM Notifications WHERE IsRead = 1")).Should().Be(2);
        (await ScalarAsync(db, "SELECT COUNT(*) FROM Notifications WHERE IsRead = 0")).Should().Be(3);
    }

    private static async Task<TestGraph> SeedGraphAsync(AppDbContext db)
    {
        var now = DateTime.UtcNow;

        var user = new User
        {
            Name = "Integration User",
            Email = "integration-" + Guid.NewGuid().ToString("N") + "@example.test",
            PasswordHash = "not-a-real-hash",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var workspace = new Workspace
        {
            Name = "Integration Workspace",
            WorkspaceType = WorkspaceType.Team,
            OwnerId = user.Id,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.Workspaces.Add(workspace);
        await db.SaveChangesAsync();

        var @case = new Case
        {
            WorkspaceId = workspace.Id,
            CaseNumber = "CASE-1",
            Title = "Integration Case",
            CaseStatus = CaseStatus.Open,
            Priority = CasePriority.Medium,
            CreatedByUserId = user.Id,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.Cases.Add(@case);
        await db.SaveChangesAsync();

        var evidence = new Evidence
        {
            CaseId = @case.Id,
            UploadedByUserId = user.Id,
            FileName = "memory.raw",
            StorageName = Guid.NewGuid().ToString("N") + ".raw",
            StoragePath = "evidence/" + Guid.NewGuid().ToString("N") + ".raw",
            EvidenceType = EvidenceType.MemoryDump,
            EvidenceStatus = EvidenceStatus.Uploaded,
            SizeBytes = 1024,
            IntegrityHash = new string('a', 64),
            UploadedAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.Evidence.Add(evidence);
        await db.SaveChangesAsync();

        var run = new AnalysisRun
        {
            EvidenceId = evidence.Id,
            InitiatedByUserId = user.Id,
            AnalysisRunStatus = AnalysisRunStatus.Queued,
            AttemptNumber = 1,
            VolatilityToolName = "volatility3",
            VolatilityToolVersion = "2.6.0",
            NormalizedSchemaVersion = "forensiq.normalized.v1",
            CurrentStage = AnalysisStage.EvidenceValidation,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.AnalysisRuns.Add(run);
        await db.SaveChangesAsync();

        var stage = new AnalysisStageEvent
        {
            AnalysisRunId = run.Id,
            Stage = AnalysisStage.EvidenceValidation,
            StageStatus = AnalysisStageStatus.Completed,
            StartedAtUtc = now,
            CompletedAtUtc = now,
            CreatedAtUtc = now,
        };
        db.AnalysisStageEvents.Add(stage);
        await db.SaveChangesAsync();

        return new TestGraph(user.Id, workspace.Id, @case.Id, evidence.Id, run.Id);
    }

    private static async Task InsertCaseAsync(
        AppDbContext db,
        TestGraph graph,
        string caseNumber,
        string? referenceNumber)
    {
        if (referenceNumber is null)
        {
            await ExecuteAsync(
                db,
                "INSERT INTO Cases (WorkspaceId, CaseNumber, Title, ReferenceNumber, CaseStatus, Priority, " +
                "CreatedByUserId, CreatedAtUtc, UpdatedAtUtc, IsDeleted) VALUES " +
                "({0}, {1}, 'Second case', NULL, 'Open', 'Medium', {2}, SYSUTCDATETIME(), SYSUTCDATETIME(), 0)",
                graph.WorkspaceId,
                caseNumber,
                graph.UserId);

            return;
        }

        await ExecuteAsync(
            db,
            "INSERT INTO Cases (WorkspaceId, CaseNumber, Title, ReferenceNumber, CaseStatus, Priority, " +
            "CreatedByUserId, CreatedAtUtc, UpdatedAtUtc, IsDeleted) VALUES " +
            "({0}, {1}, 'Second case', {2}, 'Open', 'Medium', {3}, SYSUTCDATETIME(), SYSUTCDATETIME(), 0)",
            graph.WorkspaceId,
            caseNumber,
            referenceNumber,
            graph.UserId);
    }

    private static async Task AssertSqlErrorAsync(
        AppDbContext db,
        string sql,
        int[] allowedNumbers,
        params object[] parameters)
    {
        Func<Task> action = async () => await ExecuteAsync(db, sql, parameters);

        var exception = await action.Should().ThrowAsync<SqlException>();

        allowedNumbers.Should().Contain(exception.Which.Number);
    }

    private static async Task<int> ExecuteAsync(AppDbContext db, string sql, params object[] parameters) =>
        await db.Database.ExecuteSqlRawAsync(sql, parameters);

    private static async Task<int> ScalarAsync(AppDbContext db, string sql)
    {
        var connection = db.Database.GetDbConnection();

        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync();

        return Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    private sealed record TestGraph(int UserId, int WorkspaceId, int CaseId, int EvidenceId, int RunId);
}
