using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class EvidenceConfiguration : IEntityTypeConfiguration<Evidence>
{
    public void Configure(EntityTypeBuilder<Evidence> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Evidence", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Evidence_EvidenceType", SqlConstraint.EnumIn<EvidenceType>("EvidenceType"));
            table.HasCheckConstraint("CK_Evidence_EvidenceStatus", SqlConstraint.EnumIn<EvidenceStatus>("EvidenceStatus"));
            table.HasCheckConstraint("CK_Evidence_DeletionOutcome", SqlConstraint.EnumIn<DeletionOutcome>("RawDumpDeletionOutcome"));
            table.HasCheckConstraint("CK_Evidence_SizeBytes", SqlConstraint.NonNegative("SizeBytes"));
        });
        builder.HasKey(evidence => evidence.Id);
        builder.Property(evidence => evidence.Id).UseIdentityColumn();

        builder.Property(evidence => evidence.FileName)
            .IsRequired()
            .HasMaxLength(SchemaLimits.FileName);
        builder.Property(evidence => evidence.Description)
            .HasMaxLength(1000);
        builder.Property(evidence => evidence.StorageName)
            .IsRequired()
            .HasMaxLength(SchemaLimits.StorageName);
        builder.Property(evidence => evidence.StoragePath)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Url);
        builder.Property(evidence => evidence.ContentType)
            .HasMaxLength(100);
        builder.Property(evidence => evidence.EvidenceType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(evidence => evidence.EvidenceStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(evidence => evidence.IntegrityHash)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Hash);
        builder.Property(evidence => evidence.HashAlgorithm)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("SHA-256");
        builder.Property(evidence => evidence.RawDumpDeletionOutcome)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(evidence => evidence.RawDumpDeletionMethod)
            .HasMaxLength(100);
        builder.Property(evidence => evidence.RawDumpDeletionVerification)
            .HasMaxLength(SchemaLimits.ShortText);
        builder.Property(evidence => evidence.IsDeleted)
            .HasDefaultValue(false);

        builder.HasOne<Case>()
            .WithMany()
            .HasForeignKey(evidence => evidence.CaseId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_Evidence_Cases_CaseId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(evidence => evidence.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Evidence_Users_UploadedByUserId");

        builder.HasIndex(evidence => evidence.StorageName)
            .IsUnique()
            .HasDatabaseName("UX_Evidence_StorageName");
        builder.HasIndex(evidence => evidence.CaseId)
            .HasDatabaseName("IX_Evidence_CaseId");
        builder.HasIndex(evidence => evidence.FileName)
            .HasDatabaseName("IX_Evidence_FileName");
        builder.HasIndex(evidence => evidence.IntegrityHash)
            .HasDatabaseName("IX_Evidence_IntegrityHash");

        builder.HasQueryFilter(evidence => !evidence.IsDeleted);
    }
}

public sealed class EvidenceCustodyLogConfiguration : IEntityTypeConfiguration<EvidenceCustodyLog>
{
    public void Configure(EntityTypeBuilder<EvidenceCustodyLog> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("EvidenceCustodyLog", "dbo", table =>
        {
            table.HasCheckConstraint("CK_EvidenceCustodyLog_CustodyAction", SqlConstraint.EnumIn<CustodyAction>("CustodyAction"));
        });
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Id).UseIdentityColumn();

        builder.Property(log => log.CustodyAction)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(log => log.EvidenceHash)
            .HasMaxLength(SchemaLimits.Hash);
        builder.Property(log => log.Details)
            .HasMaxLength(1000);
        builder.Property(log => log.IpAddress)
            .HasMaxLength(SchemaLimits.IpAddress);

        builder.HasOne(log => log.Evidence)
            .WithMany()
            .HasForeignKey(log => log.EvidenceId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_EvidenceCustodyLog_Evidence_EvidenceId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(log => log.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceCustodyLog_Users_PerformedByUserId");

        builder.HasIndex(log => new { log.EvidenceId, log.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_EvidenceCustodyLog_EvidenceId_CreatedAtUtc");
    }
}

public sealed class UploadSessionConfiguration : IEntityTypeConfiguration<UploadSession>
{
    public void Configure(EntityTypeBuilder<UploadSession> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("UploadSessions", "dbo", table =>
        {
            table.HasCheckConstraint("CK_UploadSessions_Status", SqlConstraint.EnumIn<UploadSessionStatus>("UploadSessionStatus"));
            table.HasCheckConstraint("CK_UploadSessions_ChunkSizeBytes", "[ChunkSizeBytes] > 0");
            table.HasCheckConstraint("CK_UploadSessions_TotalChunks", SqlConstraint.NonNegative("TotalChunks"));
            table.HasCheckConstraint("CK_UploadSessions_ReceivedBytes", SqlConstraint.NonNegative("ReceivedBytes"));
        });
        builder.HasKey(session => session.Id);
        builder.Property(session => session.Id).UseIdentityColumn();

        builder.Property(session => session.UploadSessionStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(session => session.ReceivedChunksJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("[]");
        builder.Property(session => session.FailureReason)
            .HasMaxLength(SchemaLimits.Description);

        builder.HasOne(session => session.Evidence)
            .WithMany()
            .HasForeignKey(session => session.EvidenceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_UploadSessions_Evidence_EvidenceId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(session => session.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_UploadSessions_Users_CreatedByUserId");

        builder.HasIndex(session => new { session.EvidenceId, session.UploadSessionStatus })
            .HasDatabaseName("IX_UploadSessions_EvidenceId_UploadSessionStatus");
        builder.HasIndex(session => session.ExpiresAtUtc)
            .HasDatabaseName("IX_UploadSessions_ExpiresAtUtc");
    }
}
