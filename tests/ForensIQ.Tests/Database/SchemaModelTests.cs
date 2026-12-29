using FluentAssertions;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ForensIQ.Tests.Database;

/// <summary>
/// Verifies the EF Core model without touching a database. These assertions guard the Phase 2 schema
/// contract: table count, enum storage, keys, delete rules, UTC date types, the amendment columns and
/// the search indexes.
/// </summary>
public sealed class SchemaModelTests
{
    private static readonly string[] ExpectedTables =
    [
        "AiConversations",
        "AiMessages",
        "AiOutboxRequests",
        "AnalysisOutputs",
        "AnalysisRuns",
        "AnalysisStageEvents",
        "AuditLogs",
        "CaseAssignments",
        "Cases",
        "Evidence",
        "EvidenceCustodyLog",
        "FindingEvidence",
        "ForensicFindings",
        "InvestigationNotes",
        "Investigations",
        "IocItems",
        "JobRecords",
        "NormalizedArtifacts",
        "Notifications",
        "PluginRuns",
        "RefreshTokens",
        "ReportFindings",
        "Reports",
        "ReportVersions",
        "ScoreVersions",
        "TimelineEvents",
        "Timelines",
        "UploadSessions",
        "UserTokens",
        "Users",
        "WorkspaceInvitations",
        "WorkspaceMembers",
        "Workspaces",
    ];

    [Fact]
    public void Model_contains_the_33_documented_application_tables()
    {
        var model = CreateModel();

        var tables = model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .Where(name => name is not null)
            .Select(name => name!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        tables.Should().BeEquivalentTo(ExpectedTables.OrderBy(name => name, StringComparer.Ordinal));
        tables.Should().HaveCount(33);
    }

    [Fact]
    public void Every_enum_property_is_stored_as_a_string_with_a_check_constraint()
    {
        var model = CreateModel();

        var enumProperties = model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(property => IsEnum(property.ClrType))
            .ToArray();

        enumProperties.Should().NotBeEmpty();

        foreach (var property in enumProperties)
        {
            property.GetColumnType().Should().StartWith(
                "nvarchar",
                $"{property.DeclaringType.GetTableName()}.{property.GetColumnName()} is an enum and must use string storage");

            var table = (IEntityType)property.DeclaringType;
            table.GetCheckConstraints().Should().Contain(
                constraint => constraint.Sql.Contains(
                    "[" + property.GetColumnName() + "]",
                    StringComparison.Ordinal),
                $"{table.GetTableName()}.{property.GetColumnName()} needs an enum CHECK constraint");
        }
    }

    [Fact]
    public void Append_only_and_high_volume_tables_use_bigint_identity_keys()
    {
        var model = CreateModel();

        string[] bigintTables =
        [
            "AuditLogs",
            "EvidenceCustodyLog",
            "NormalizedArtifacts",
            "TimelineEvents",
        ];

        foreach (var tableName in bigintTables)
        {
            var id = GetEntity(model, tableName).FindProperty("Id");
            id.Should().NotBeNull();
            id!.GetColumnType().Should().Be("bigint");
            id.ValueGenerated.Should().Be(ValueGenerated.OnAdd);
        }

        var caseId = GetEntity(model, "Cases").FindProperty("Id");
        caseId!.GetColumnType().Should().Be("int");
    }

    [Fact]
    public void Rowversion_is_configured_on_mutable_aggregates()
    {
        var model = CreateModel();

        string[] versionedTables = ["Cases", "Investigations", "ForensicFindings", "Reports"];

        foreach (var tableName in versionedTables)
        {
            var rowVersion = GetEntity(model, tableName).FindProperty("RowVersion");
            rowVersion.Should().NotBeNull();
            rowVersion!.GetColumnType().Should().Be("rowversion");
            rowVersion.IsConcurrencyToken.Should().BeTrue();
            rowVersion.ValueGenerated.Should().Be(ValueGenerated.OnAddOrUpdate);
        }
    }

    [Fact]
    public void Every_foreign_key_to_Users_is_restrict()
    {
        var model = CreateModel();

        var fksToUsers = model.GetEntityTypes()
            .SelectMany(entity => entity.GetForeignKeys())
            .Where(fk => fk.PrincipalEntityType.GetTableName() == "Users")
            .ToArray();

        fksToUsers.Should().NotBeEmpty();

        foreach (var fk in fksToUsers)
        {
            fk.DeleteBehavior.Should().Be(
                DeleteBehavior.Restrict,
                $"{fk.GetConstraintName()} must never delete or null forensic history");
        }
    }

    [Fact]
    public void Case_owned_hierarchy_cascades_from_the_workspace()
    {
        var model = CreateModel();

        (string Referencing, string Principal)[] cascades =
        [
            ("Cases", "Workspaces"),
            ("CaseAssignments", "Cases"),
            ("Evidence", "Cases"),
            ("UploadSessions", "Evidence"),
            ("AnalysisRuns", "Evidence"),
            ("PluginRuns", "AnalysisRuns"),
            ("AnalysisStageEvents", "AnalysisRuns"),
            ("AnalysisOutputs", "AnalysisRuns"),
            ("NormalizedArtifacts", "AnalysisRuns"),
            ("Investigations", "Cases"),
            ("InvestigationNotes", "Investigations"),
            ("ForensicFindings", "Investigations"),
            ("IocItems", "Investigations"),
            ("Timelines", "Investigations"),
            ("TimelineEvents", "Timelines"),
            ("Reports", "Investigations"),
            ("ReportVersions", "Reports"),
            ("ReportFindings", "ReportVersions"),
            ("AiConversations", "Cases"),
            ("AiMessages", "AiConversations"),
            ("AiOutboxRequests", "AnalysisRuns"),
        ];

        foreach (var (referencing, principal) in cascades)
        {
            GetEntity(model, referencing)
                .GetForeignKeys()
                .Should().Contain(
                    fk => fk.PrincipalEntityType.GetTableName() == principal &&
                          fk.DeleteBehavior == DeleteBehavior.Cascade,
                    $"{referencing} should cascade from {principal}");
        }
    }

    [Fact]
    public void All_date_time_columns_are_datetime2_3()
    {
        var model = CreateModel();

        var dateProperties = model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(property => property.ClrType == typeof(DateTime) ||
                               property.ClrType == typeof(DateTime?))
            .ToArray();

        dateProperties.Should().NotBeEmpty();

        foreach (var property in dateProperties)
        {
            property.GetColumnType().Should().Be(
                "datetime2(3)",
                $"{property.DeclaringType.GetTableName()}.{property.GetColumnName()} must be UTC datetime2(3)");
        }
    }

    [Fact]
    public void Amendment_columns_and_indexes_match_the_specification()
    {
        var model = CreateModel();

        var cases = GetEntity(model, "Cases");
        var priority = cases.FindProperty(nameof(ForensIQ.Core.Entities.Case.Priority));
        priority.Should().NotBeNull();
        priority!.GetColumnType().Should().Be("nvarchar(20)");
        priority.IsNullable.Should().BeFalse();
        priority.GetDefaultValue()!.ToString().Should().Be(nameof(CasePriority.Medium));

        var referenceNumber = cases.FindProperty(nameof(ForensIQ.Core.Entities.Case.ReferenceNumber));
        referenceNumber!.GetMaxLength().Should().Be(64);

        var tags = cases.FindProperty(nameof(ForensIQ.Core.Entities.Case.Tags));
        tags!.GetMaxLength().Should().Be(500);

        cases.GetCheckConstraints().Should().Contain(
            constraint => constraint.Name == "CK_Cases_Tags_Json" &&
                          constraint.Sql.Contains("ISJSON", StringComparison.Ordinal));

        var filteredIndex = cases.GetIndexes().Single(
            index => index.GetDatabaseName() == "UX_Cases_WorkspaceId_ReferenceNumber");
        filteredIndex.IsUnique.Should().BeTrue();
        filteredIndex.GetFilter().Should().Be("[ReferenceNumber] IS NOT NULL");

        cases.GetIndexes().Should().Contain(index => index.GetDatabaseName() == "IX_Cases_Title");

        var evidence = GetEntity(model, "Evidence");
        evidence.FindProperty(nameof(ForensIQ.Core.Entities.Evidence.FileName))!.GetMaxLength().Should().Be(512);
        evidence.FindProperty(nameof(ForensIQ.Core.Entities.Evidence.Description))!.GetMaxLength().Should().Be(1000);
        evidence.GetIndexes().Should().Contain(index => index.GetDatabaseName() == "IX_Evidence_FileName");

        var runs = GetEntity(model, "AnalysisRuns");
        var currentStage = runs.FindProperty(nameof(ForensIQ.Core.Entities.AnalysisRun.CurrentStage));
        currentStage!.GetColumnType().Should().Be("nvarchar(50)");
        currentStage!.IsNullable.Should().BeTrue();

        var stages = GetEntity(model, "AnalysisStageEvents");
        var stageIndex = stages.GetIndexes().Single(
            index => index.GetDatabaseName() == "UX_AnalysisStageEvents_AnalysisRunId_Stage");
        stageIndex.IsUnique.Should().BeTrue();

        var notifications = GetEntity(model, "Notifications");
        notifications.FindProperty(nameof(ForensIQ.Core.Entities.Notification.Type)).Should().NotBeNull();
        notifications.FindProperty(nameof(ForensIQ.Core.Entities.Notification.TargetType)).Should().NotBeNull();
        notifications.FindProperty(nameof(ForensIQ.Core.Entities.Notification.TargetId)).Should().NotBeNull();
    }

    [Fact]
    public void Retired_enum_values_are_absent_from_the_model_constraints()
    {
        var model = CreateModel();

        var caseChecks = GetEntity(model, "Cases").GetCheckConstraints()
            .Select(constraint => constraint.Sql)
            .ToArray();

        caseChecks.Should().Contain(sql => sql.Contains("UnderReview", StringComparison.Ordinal));
        caseChecks.Should().NotContain(sql => sql.Contains("PendingReview", StringComparison.Ordinal));

        var runChecks = GetEntity(model, "AnalysisRuns").GetCheckConstraints()
            .Select(constraint => constraint.Sql)
            .ToArray();

        runChecks.Should().Contain(sql => sql.Contains("CompletedWithWarnings", StringComparison.Ordinal));
        runChecks.Should().NotContain(sql => sql.Contains("PartiallyCompleted", StringComparison.Ordinal));
    }

    private static IModel CreateModel()
    {
        using var context = CreateContext();
        return context.GetService<IDesignTimeModel>().Model;
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                "Server=(localdb)\\MSSQLLocalDB;Database=ForensIQ.ModelOnly;Trusted_Connection=True;" +
                "TrustServerCertificate=True;Connect Timeout=1")
            .Options;

        return new AppDbContext(options);
    }

    private static IEntityType GetEntity(IModel model, string tableName) =>
        model.GetEntityTypes().Single(entity => entity.GetTableName() == tableName);

    private static bool IsEnum(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying.IsEnum;
    }
}
