using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class ForensicFindingConfiguration : IEntityTypeConfiguration<ForensicFinding>
{
    public void Configure(EntityTypeBuilder<ForensicFinding> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("ForensicFindings", "dbo", table =>
        {
            table.HasCheckConstraint("CK_ForensicFindings_Severity", SqlConstraint.EnumIn<FindingSeverity>("Severity"));
            table.HasCheckConstraint("CK_ForensicFindings_VerificationStatus", SqlConstraint.EnumIn<VerificationStatus>("VerificationStatus"));
            table.HasCheckConstraint("CK_ForensicFindings_RiskScore", SqlConstraint.Between("RiskScore", 0, 100));
            table.HasCheckConstraint("CK_ForensicFindings_AiConfidence", "[AiConfidence] IS NULL OR [AiConfidence] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_ForensicFindings_AiScore", "[AiScore] IS NULL OR [AiScore] BETWEEN 0 AND 100");
        });
        builder.HasKey(finding => finding.Id);
        builder.Property(finding => finding.Id).UseIdentityColumn();

        builder.Property(finding => finding.Title)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Title);
        builder.Property(finding => finding.Description)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Description);
        builder.Property(finding => finding.Category)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(finding => finding.Severity)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(finding => finding.VerificationStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(finding => finding.AttackTechniqueId)
            .HasMaxLength(SchemaLimits.TechniqueId);
        builder.Property(finding => finding.AttackTactic)
            .HasMaxLength(100);
        builder.Property(finding => finding.ScoreBreakdownJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");
        builder.Property(finding => finding.ProvenanceJson)
            .HasColumnType("nvarchar(max)");
        builder.Property(finding => finding.DeduplicationKey)
            .HasMaxLength(200);
        builder.Property(finding => finding.VerificationNote)
            .HasMaxLength(2000);
        builder.Property(finding => finding.RowVersion).IsRowVersion();

        builder.HasOne<Investigation>()
            .WithMany()
            .HasForeignKey(finding => finding.InvestigationId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_ForensicFindings_Investigations_InvestigationId");
        builder.HasOne<AnalysisRun>()
            .WithMany()
            .HasForeignKey(finding => finding.AnalysisRunId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_ForensicFindings_AnalysisRuns_AnalysisRunId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(finding => finding.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ForensicFindings_Users_CreatedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(finding => finding.VerifiedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ForensicFindings_Users_VerifiedByUserId");

        builder.HasIndex(finding => new { finding.InvestigationId, finding.VerificationStatus, finding.Severity })
            .HasDatabaseName("IX_ForensicFindings_InvestigationId_VerificationStatus_Severity");
        builder.HasIndex(finding => new { finding.AnalysisRunId, finding.DeduplicationKey })
            .IsUnique()
            .HasFilter("[AnalysisRunId] IS NOT NULL AND [DeduplicationKey] IS NOT NULL")
            .HasDatabaseName("UX_ForensicFindings_AnalysisRunId_DeduplicationKey");
    }
}

public sealed class FindingEvidenceConfiguration : IEntityTypeConfiguration<FindingEvidence>
{
    public void Configure(EntityTypeBuilder<FindingEvidence> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("FindingEvidence", "dbo");
        builder.HasKey(link => link.Id);
        builder.Property(link => link.Id).UseIdentityColumn();

        builder.Property(link => link.ArtifactReference)
            .HasMaxLength(200);

        builder.HasOne<ForensicFinding>()
            .WithMany()
            .HasForeignKey(link => link.ForensicFindingId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_FindingEvidence_ForensicFindings_ForensicFindingId");
        builder.HasOne<Evidence>()
            .WithMany()
            .HasForeignKey(link => link.EvidenceId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_FindingEvidence_Evidence_EvidenceId");

        builder.HasIndex(link => new { link.ForensicFindingId, link.EvidenceId })
            .IsUnique()
            .HasDatabaseName("UX_FindingEvidence_ForensicFindingId_EvidenceId");
        builder.HasIndex(link => link.EvidenceId)
            .HasDatabaseName("IX_FindingEvidence_EvidenceId");
    }
}

public sealed class ScoreVersionConfiguration : IEntityTypeConfiguration<ScoreVersion>
{
    public void Configure(EntityTypeBuilder<ScoreVersion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("ScoreVersions", "dbo", table =>
        {
            table.HasCheckConstraint("CK_ScoreVersions_DeterministicScore", SqlConstraint.Between("DeterministicScore", 0, 100));
            table.HasCheckConstraint("CK_ScoreVersions_AiConfidence", "[AiConfidence] IS NULL OR [AiConfidence] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_ScoreVersions_BlendedScore", SqlConstraint.Between("BlendedScore", 0, 100));
        });
        builder.HasKey(score => score.Id);
        builder.Property(score => score.Id).UseIdentityColumn();

        builder.Property(score => score.Version)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);
        builder.Property(score => score.BreakdownJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");

        builder.HasOne<AnalysisRun>()
            .WithMany()
            .HasForeignKey(score => score.AnalysisRunId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_ScoreVersions_AnalysisRuns_AnalysisRunId");
        builder.HasOne<ForensicFinding>()
            .WithMany()
            .HasForeignKey(score => score.ForensicFindingId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_ScoreVersions_ForensicFindings_ForensicFindingId");

        builder.HasIndex(score => new { score.AnalysisRunId, score.IsCurrent })
            .HasDatabaseName("IX_ScoreVersions_AnalysisRunId_IsCurrent");
        builder.HasIndex(score => score.ForensicFindingId)
            .HasDatabaseName("IX_ScoreVersions_ForensicFindingId");
    }
}

public sealed class IocItemConfiguration : IEntityTypeConfiguration<IocItem>
{
    public void Configure(EntityTypeBuilder<IocItem> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("IocItems", "dbo", table =>
        {
            table.HasCheckConstraint("CK_IocItems_IocType", SqlConstraint.EnumIn<IocType>("IocType"));
        });
        builder.HasKey(ioc => ioc.Id);
        builder.Property(ioc => ioc.Id).UseIdentityColumn();

        builder.Property(ioc => ioc.IocType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(ioc => ioc.Value)
            .IsRequired()
            .HasMaxLength(SchemaLimits.ShortText);
        builder.Property(ioc => ioc.NormalizedValue)
            .IsRequired()
            .HasMaxLength(SchemaLimits.ShortText);
        builder.Property(ioc => ioc.Description)
            .HasMaxLength(SchemaLimits.Description);
        builder.Property(ioc => ioc.EnrichmentJson)
            .HasColumnType("nvarchar(max)");

        builder.HasOne<Investigation>()
            .WithMany()
            .HasForeignKey(ioc => ioc.InvestigationId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_IocItems_Investigations_InvestigationId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(ioc => ioc.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_IocItems_Users_CreatedByUserId");

        builder.HasIndex(ioc => new { ioc.InvestigationId, ioc.IocType, ioc.NormalizedValue })
            .IsUnique()
            .HasDatabaseName("UX_IocItems_InvestigationId_IocType_NormalizedValue");
    }
}
