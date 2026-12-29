using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class AnalysisRunConfiguration : IEntityTypeConfiguration<AnalysisRun>
{
    public void Configure(EntityTypeBuilder<AnalysisRun> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AnalysisRuns", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AnalysisRuns_Status", SqlConstraint.EnumIn<AnalysisRunStatus>("AnalysisRunStatus"));
            table.HasCheckConstraint("CK_AnalysisRuns_DeletionOutcome", SqlConstraint.EnumIn<DeletionOutcome>("RawDumpDeletionOutcome"));
            table.HasCheckConstraint("CK_AnalysisRuns_AttemptNumber", "[AttemptNumber] > 0");
            table.HasCheckConstraint("CK_AnalysisRuns_DeterministicScore", "[DeterministicScore] IS NULL OR [DeterministicScore] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_AnalysisRuns_AiBlendedScore", "[AiBlendedScore] IS NULL OR [AiBlendedScore] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_AnalysisRuns_CurrentStage", "[CurrentStage] IS NULL OR " + SqlConstraint.EnumIn<AnalysisStage>("CurrentStage"));
        });
        builder.HasKey(run => run.Id);
        builder.Property(run => run.Id).UseIdentityColumn();

        builder.Property(run => run.AnalysisRunStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(run => run.VolatilityToolName)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(run => run.VolatilityToolVersion)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);
        builder.Property(run => run.NormalizedSchemaVersion)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);
        builder.Property(run => run.CorrelationId)
            .HasMaxLength(SchemaLimits.CorrelationId);
        builder.Property(run => run.FailureReason)
            .HasMaxLength(SchemaLimits.Description);
        builder.Property(run => run.RawDumpDeletionOutcome)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(run => run.RawDumpDeletionMethod)
            .HasMaxLength(100);
        builder.Property(run => run.RawDumpDeletionVerification)
            .HasMaxLength(SchemaLimits.ShortText);
        builder.Property(run => run.CurrentStage)
            .HasConversion<string>()
            .HasMaxLength(50);

        builder.HasOne<Evidence>()
            .WithMany()
            .HasForeignKey(run => run.EvidenceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_AnalysisRuns_Evidence_EvidenceId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(run => run.InitiatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AnalysisRuns_Users_InitiatedByUserId");

        builder.HasIndex(run => new { run.EvidenceId, run.AnalysisRunStatus })
            .HasDatabaseName("IX_AnalysisRuns_EvidenceId_AnalysisRunStatus");
        builder.HasIndex(run => new { run.EvidenceId, run.AttemptNumber })
            .IsUnique()
            .HasDatabaseName("UX_AnalysisRuns_EvidenceId_AttemptNumber");
    }
}

public sealed class PluginRunConfiguration : IEntityTypeConfiguration<PluginRun>
{
    public void Configure(EntityTypeBuilder<PluginRun> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("PluginRuns", "dbo", table =>
        {
            table.HasCheckConstraint("CK_PluginRuns_Status", SqlConstraint.EnumIn<PluginRunStatus>("PluginRunStatus"));
            table.HasCheckConstraint("CK_PluginRuns_DurationMs", "[DurationMs] IS NULL OR [DurationMs] >= 0");
            table.HasCheckConstraint("CK_PluginRuns_RowCount", "[RowCount] IS NULL OR [RowCount] >= 0");
        });
        builder.HasKey(pluginRun => pluginRun.Id);
        builder.Property(pluginRun => pluginRun.Id).UseIdentityColumn();

        builder.Property(pluginRun => pluginRun.PluginName)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(pluginRun => pluginRun.PluginVersion)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);
        builder.Property(pluginRun => pluginRun.PluginRunStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(pluginRun => pluginRun.OutputPath)
            .HasMaxLength(SchemaLimits.Url);
        builder.Property(pluginRun => pluginRun.ParametersJson)
            .HasColumnType("nvarchar(max)");
        builder.Property(pluginRun => pluginRun.ErrorMessage)
            .HasMaxLength(SchemaLimits.Description);

        builder.HasOne<AnalysisRun>()
            .WithMany()
            .HasForeignKey(pluginRun => pluginRun.AnalysisRunId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_PluginRuns_AnalysisRuns_AnalysisRunId");

        builder.HasIndex(pluginRun => new { pluginRun.AnalysisRunId, pluginRun.PluginName })
            .IsUnique()
            .HasDatabaseName("UX_PluginRuns_AnalysisRunId_PluginName");
    }
}

public sealed class AnalysisOutputConfiguration : IEntityTypeConfiguration<AnalysisOutput>
{
    public void Configure(EntityTypeBuilder<AnalysisOutput> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AnalysisOutputs", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AnalysisOutputs_OutputFormat", SqlConstraint.EnumIn<AnalysisOutputFormat>("OutputFormat"));
            table.HasCheckConstraint("CK_AnalysisOutputs_SizeBytes", SqlConstraint.NonNegative("SizeBytes"));
        });
        builder.HasKey(output => output.Id);
        builder.Property(output => output.Id).UseIdentityColumn();

        builder.Property(output => output.OutputFormat)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(output => output.SchemaVersion)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);
        builder.Property(output => output.StoragePath)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Url);
        builder.Property(output => output.Sha256)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Hash);
        builder.Property(output => output.AiResponseReference)
            .HasMaxLength(200);
        builder.Property(output => output.IsRetained)
            .HasDefaultValue(true);

        builder.HasOne<AnalysisRun>()
            .WithMany()
            .HasForeignKey(output => output.AnalysisRunId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_AnalysisOutputs_AnalysisRuns_AnalysisRunId");

        builder.HasIndex(output => new { output.AnalysisRunId, output.OutputFormat })
            .HasDatabaseName("IX_AnalysisOutputs_AnalysisRunId_OutputFormat");
    }
}

public sealed class NormalizedArtifactConfiguration : IEntityTypeConfiguration<NormalizedArtifact>
{
    public void Configure(EntityTypeBuilder<NormalizedArtifact> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("NormalizedArtifacts", "dbo", table =>
        {
            table.HasCheckConstraint("CK_NormalizedArtifacts_ArtifactType", SqlConstraint.EnumIn<NormalizedArtifactType>("ArtifactType"));
        });
        builder.HasKey(artifact => artifact.Id);
        builder.Property(artifact => artifact.Id).UseIdentityColumn();

        builder.Property(artifact => artifact.StableId)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(artifact => artifact.ArtifactType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(artifact => artifact.Name)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Title);
        builder.Property(artifact => artifact.DataJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");

        builder.HasOne<AnalysisRun>()
            .WithMany()
            .HasForeignKey(artifact => artifact.AnalysisRunId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_NormalizedArtifacts_AnalysisRuns_AnalysisRunId");

        builder.HasIndex(artifact => new { artifact.AnalysisRunId, artifact.StableId })
            .IsUnique()
            .HasDatabaseName("UX_NormalizedArtifacts_AnalysisRunId_StableId");
        builder.HasIndex(artifact => new { artifact.AnalysisRunId, artifact.ArtifactType })
            .HasDatabaseName("IX_NormalizedArtifacts_AnalysisRunId_ArtifactType");
    }
}

public sealed class AnalysisStageEventConfiguration : IEntityTypeConfiguration<AnalysisStageEvent>
{
    public void Configure(EntityTypeBuilder<AnalysisStageEvent> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AnalysisStageEvents", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AnalysisStageEvents_Stage", SqlConstraint.EnumIn<AnalysisStage>("Stage"));
            table.HasCheckConstraint("CK_AnalysisStageEvents_Status", SqlConstraint.EnumIn<AnalysisStageStatus>("StageStatus"));
        });
        builder.HasKey(stageEvent => stageEvent.Id);
        builder.Property(stageEvent => stageEvent.Id).UseIdentityColumn();

        builder.Property(stageEvent => stageEvent.Stage)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);
        builder.Property(stageEvent => stageEvent.StageStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(stageEvent => stageEvent.ErrorMessage)
            .HasMaxLength(SchemaLimits.Description);

        builder.HasOne<AnalysisRun>()
            .WithMany()
            .HasForeignKey(stageEvent => stageEvent.AnalysisRunId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_AnalysisStageEvents_AnalysisRuns_AnalysisRunId");

        builder.HasIndex(stageEvent => new { stageEvent.AnalysisRunId, stageEvent.Stage })
            .IsUnique()
            .HasDatabaseName("UX_AnalysisStageEvents_AnalysisRunId_Stage");
    }
}

