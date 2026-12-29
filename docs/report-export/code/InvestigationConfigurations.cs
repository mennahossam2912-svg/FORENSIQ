using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class InvestigationConfiguration : IEntityTypeConfiguration<Investigation>
{
    public void Configure(EntityTypeBuilder<Investigation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Investigations", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Investigations_Status", SqlConstraint.EnumIn<InvestigationStatus>("InvestigationStatus"));
        });
        builder.HasKey(investigation => investigation.Id);
        builder.Property(investigation => investigation.Id).UseIdentityColumn();

        builder.Property(investigation => investigation.Title)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Title);
        builder.Property(investigation => investigation.Summary)
            .HasMaxLength(SchemaLimits.Description);
        builder.Property(investigation => investigation.InvestigationStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(investigation => investigation.RowVersion).IsRowVersion();

        builder.HasOne<Case>()
            .WithMany()
            .HasForeignKey(investigation => investigation.CaseId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_Investigations_Cases_CaseId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(investigation => investigation.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Investigations_Users_CreatedByUserId");

        builder.HasIndex(investigation => investigation.CaseId)
            .IsUnique()
            .HasDatabaseName("UX_Investigations_CaseId");
    }
}

public sealed class InvestigationNoteConfiguration : IEntityTypeConfiguration<InvestigationNote>
{
    public void Configure(EntityTypeBuilder<InvestigationNote> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("InvestigationNotes", "dbo");
        builder.HasKey(note => note.Id);
        builder.Property(note => note.Id).UseIdentityColumn();

        builder.Property(note => note.Content)
            .IsRequired()
            .HasMaxLength(SchemaLimits.LongText);

        builder.HasOne<Investigation>()
            .WithMany()
            .HasForeignKey(note => note.InvestigationId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_InvestigationNotes_Investigations_InvestigationId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(note => note.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_InvestigationNotes_Users_AuthorUserId");

        builder.HasIndex(note => new { note.InvestigationId, note.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_InvestigationNotes_InvestigationId_CreatedAtUtc");
    }
}
