using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class AiConversationConfiguration : IEntityTypeConfiguration<AiConversation>
{
    public void Configure(EntityTypeBuilder<AiConversation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AiConversations", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AiConversations_Status", SqlConstraint.EnumIn<AiConversationStatus>("AiConversationStatus"));
        });
        builder.HasKey(conversation => conversation.Id);
        builder.Property(conversation => conversation.Id).UseIdentityColumn();

        builder.Property(conversation => conversation.Title)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Title);
        builder.Property(conversation => conversation.AiConversationStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(conversation => conversation.Provider)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(conversation => conversation.Model)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasOne<Case>()
            .WithMany()
            .HasForeignKey(conversation => conversation.CaseId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_AiConversations_Cases_CaseId");
        builder.HasOne<Investigation>()
            .WithMany()
            .HasForeignKey(conversation => conversation.InvestigationId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_AiConversations_Investigations_InvestigationId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(conversation => conversation.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AiConversations_Users_UserId");

        builder.HasIndex(conversation => new { conversation.CaseId, conversation.UserId })
            .HasDatabaseName("IX_AiConversations_CaseId_UserId");
    }
}

public sealed class AiMessageConfiguration : IEntityTypeConfiguration<AiMessage>
{
    public void Configure(EntityTypeBuilder<AiMessage> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AiMessages", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AiMessages_Role", SqlConstraint.EnumIn<AiMessageRole>("AiMessageRole"));
            table.HasCheckConstraint("CK_AiMessages_SequenceNumber", SqlConstraint.NonNegative("SequenceNumber"));
        });
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).UseIdentityColumn();

        builder.Property(message => message.AiMessageRole)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(message => message.Content)
            .IsRequired()
            .HasColumnType("nvarchar(max)");
        builder.Property(message => message.ContentHash)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Hash);
        builder.Property(message => message.EvidenceReferencesJson)
            .HasColumnType("nvarchar(max)");
        builder.Property(message => message.ProviderRequestId)
            .HasMaxLength(200);

        builder.HasOne<AiConversation>()
            .WithMany()
            .HasForeignKey(message => message.AiConversationId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_AiMessages_AiConversations_AiConversationId");

        builder.HasIndex(message => new { message.AiConversationId, message.SequenceNumber })
            .IsUnique()
            .HasDatabaseName("UX_AiMessages_AiConversationId_SequenceNumber");
    }
}

public sealed class AiOutboxRequestConfiguration : IEntityTypeConfiguration<AiOutboxRequest>
{
    public void Configure(EntityTypeBuilder<AiOutboxRequest> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AiOutboxRequests", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AiOutboxRequests_Status", SqlConstraint.EnumIn<AiOutboxStatus>("AiOutboxStatus"));
            table.HasCheckConstraint("CK_AiOutboxRequests_AttemptCount", SqlConstraint.NonNegative("AttemptCount"));
        });
        builder.HasKey(request => request.Id);
        builder.Property(request => request.Id).UseIdentityColumn();

        builder.Property(request => request.IdempotencyKey)
            .IsRequired()
            .HasMaxLength(SchemaLimits.TokenHash);
        builder.Property(request => request.AiOutboxStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(request => request.ContractVersion)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);
        builder.Property(request => request.RequestHash)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Hash);
        builder.Property(request => request.RequestJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");
        builder.Property(request => request.ResponseJson)
            .HasColumnType("nvarchar(max)");
        builder.Property(request => request.ResponseHash)
            .HasMaxLength(SchemaLimits.Hash);
        builder.Property(request => request.LeaseOwner)
            .HasMaxLength(200);
        builder.Property(request => request.LastError)
            .HasMaxLength(SchemaLimits.Description);

        builder.HasOne<AnalysisRun>()
            .WithMany()
            .HasForeignKey(request => request.AnalysisRunId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_AiOutboxRequests_AnalysisRuns_AnalysisRunId");

        builder.HasIndex(request => request.AnalysisRunId)
            .IsUnique()
            .HasDatabaseName("UX_AiOutboxRequests_AnalysisRunId");
        builder.HasIndex(request => request.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("UX_AiOutboxRequests_IdempotencyKey");
        builder.HasIndex(request => new { request.AiOutboxStatus, request.NextAttemptAtUtc })
            .HasDatabaseName("IX_AiOutboxRequests_AiOutboxStatus_NextAttemptAtUtc");
    }
}
