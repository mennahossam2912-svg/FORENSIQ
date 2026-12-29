using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Reports", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Reports_ReportType", SqlConstraint.EnumIn<ReportType>("ReportType"));
            table.HasCheckConstraint("CK_Reports_ReportStatus", SqlConstraint.EnumIn<ReportStatus>("ReportStatus"));
            table.HasCheckConstraint("CK_Reports_LatestVersionNumber", "[LatestVersionNumber] > 0");
        });
        builder.HasKey(report => report.Id);
        builder.Property(report => report.Id).UseIdentityColumn();

        builder.Property(report => report.ReportType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(report => report.Title)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Title);
        builder.Property(report => report.ReportStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(report => report.ReviewNote)
            .HasMaxLength(2000);
        builder.Property(report => report.RowVersion).IsRowVersion();

        builder.HasOne<Investigation>()
            .WithMany()
            .HasForeignKey(report => report.InvestigationId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_Reports_Investigations_InvestigationId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(report => report.GeneratedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Reports_Users_GeneratedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(report => report.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Reports_Users_ReviewedByUserId");

        builder.HasIndex(report => new { report.InvestigationId, report.ReportType })
            .HasDatabaseName("IX_Reports_InvestigationId_ReportType");
    }
}

public sealed class ReportVersionConfiguration : IEntityTypeConfiguration<ReportVersion>
{
    public void Configure(EntityTypeBuilder<ReportVersion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("ReportVersions", "dbo", table =>
        {
            table.HasCheckConstraint("CK_ReportVersions_Status", SqlConstraint.EnumIn<ReportStatus>("ReportStatus"));
            table.HasCheckConstraint("CK_ReportVersions_VersionNumber", "[VersionNumber] > 0");
            table.HasCheckConstraint("CK_ReportVersions_SizeBytes", SqlConstraint.NonNegative("SizeBytes"));
        });
        builder.HasKey(version => version.Id);
        builder.Property(version => version.Id).UseIdentityColumn();

        builder.Property(version => version.ReportStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(version => version.StoragePath)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Url);
        builder.Property(version => version.Sha256)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Hash);
        builder.Property(version => version.SnapshotJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");
        builder.Property(version => version.SchemaVersion)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);

        builder.HasOne<Report>()
            .WithMany()
            .HasForeignKey(version => version.ReportId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_ReportVersions_Reports_ReportId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(version => version.GeneratedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ReportVersions_Users_GeneratedByUserId");

        builder.HasIndex(version => new { version.ReportId, version.VersionNumber })
            .IsUnique()
            .HasDatabaseName("UX_ReportVersions_ReportId_VersionNumber");
    }
}

public sealed class ReportFindingConfiguration : IEntityTypeConfiguration<ReportFinding>
{
    public void Configure(EntityTypeBuilder<ReportFinding> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("ReportFindings", "dbo");
        builder.HasKey(link => link.Id);
        builder.Property(link => link.Id).UseIdentityColumn();

        builder.HasOne<ReportVersion>()
            .WithMany()
            .HasForeignKey(link => link.ReportVersionId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_ReportFindings_ReportVersions_ReportVersionId");
        builder.HasOne<ForensicFinding>()
            .WithMany()
            .HasForeignKey(link => link.ForensicFindingId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_ReportFindings_ForensicFindings_ForensicFindingId");

        builder.HasIndex(link => new { link.ReportVersionId, link.ForensicFindingId })
            .IsUnique()
            .HasDatabaseName("UX_ReportFindings_ReportVersionId_ForensicFindingId");
        builder.HasIndex(link => link.ForensicFindingId)
            .HasDatabaseName("IX_ReportFindings_ForensicFindingId");
    }
}
