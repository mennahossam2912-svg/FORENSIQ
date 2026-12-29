using FluentValidation;
using ForensIQ.Api.Contracts.Analysis;
using ForensIQ.Api.Contracts.Assistant;
using ForensIQ.Api.Contracts.Auth;
using ForensIQ.Api.Contracts.Cases;
using ForensIQ.Api.Contracts.Evidence;
using ForensIQ.Api.Contracts.Findings;
using ForensIQ.Api.Contracts.Reports;
using ForensIQ.Api.Contracts.Search;
using ForensIQ.Api.Contracts.Users;
using ForensIQ.Api.Contracts.Workspaces;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;
using ForensIQ.Core.Security;
using Microsoft.Extensions.Options;

namespace ForensIQ.Api.Validation;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Name);

        RuleFor(request => request.Email)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Email)
            .EmailAddress();

        RuleFor(request => request.Password)
            .NotEmpty()
            .MaximumLength(AuthenticationRules.PasswordMaxLength)
            .Must(AuthenticationRules.IsPasswordAcceptable)
            .WithMessage(
                $"Password must be {AuthenticationRules.PasswordMinLength}-{AuthenticationRules.PasswordMaxLength} " +
                "characters and contain at least three of: lowercase, uppercase, digit, symbol.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Email)
            .EmailAddress();

        RuleFor(request => request.Password)
            .NotEmpty()
            .MaximumLength(AuthenticationRules.PasswordMaxLength);
    }
}

public sealed class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator()
    {
        RuleFor(request => request.Token)
            .NotEmpty()
            .MaximumLength(256);
    }
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Email)
            .EmailAddress();
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.Token)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(request => request.NewPassword)
            .NotEmpty()
            .MaximumLength(AuthenticationRules.PasswordMaxLength)
            .Must(AuthenticationRules.IsPasswordAcceptable)
            .WithMessage(
                $"Password must be {AuthenticationRules.PasswordMinLength}-{AuthenticationRules.PasswordMaxLength} " +
                "characters and contain at least three of: lowercase, uppercase, digit, symbol.");
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Name);
    }
}

public sealed class CreateWorkspaceRequestValidator : AbstractValidator<CreateWorkspaceRequest>
{
    public CreateWorkspaceRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Name);
    }
}

public sealed class UpdateWorkspaceRequestValidator : AbstractValidator<UpdateWorkspaceRequest>
{
    public UpdateWorkspaceRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Name);
    }
}

public sealed class UpdateMemberRoleRequestValidator : AbstractValidator<UpdateMemberRoleRequest>
{
    public UpdateMemberRoleRequestValidator()
    {
        RuleFor(request => request.Role).IsInEnum();
    }
}

public sealed class CreateInvitationRequestValidator : AbstractValidator<CreateInvitationRequest>
{
    public CreateInvitationRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .MaximumLength(SchemaLimits.Email)
            .EmailAddress();

        RuleFor(request => request.Role).IsInEnum();
    }
}

public sealed class AcceptInvitationRequestValidator : AbstractValidator<AcceptInvitationRequest>
{
    public AcceptInvitationRequestValidator()
    {
        RuleFor(request => request.Token)
            .NotEmpty()
            .MaximumLength(256);
    }
}

public sealed class WorkspaceRoleRequestValidator : AbstractValidator<WorkspaceRoleRequest>
{
    public WorkspaceRoleRequestValidator()
    {
        RuleFor(request => request.Role).IsInEnum().WithMessage("Role must be Supervisor or Investigator.");
    }
}

public sealed class CreateCaseRequestValidator : AbstractValidator<CreateCaseRequest>
{
    public CreateCaseRequestValidator()
    {
        RuleFor(request => request.WorkspaceId).GreaterThan(0);
        RuleFor(request => request.Title).NotEmpty().MaximumLength(SchemaLimits.Title);
        RuleFor(request => request.Description).MaximumLength(SchemaLimits.Description);
        RuleFor(request => request.ReferenceNumber).MaximumLength(64);
        RuleFor(request => request.Priority).IsInEnum();
        RuleFor(request => request.Tags).Must(CaseValidation.BeValidTags).WithMessage(CaseValidation.TagMessage);
        RuleFor(request => request.AssigneeIds)
            .Must(CaseValidation.BeValidIds)
            .WithMessage("Assignee ids must be unique positive numbers (max 20).");
    }
}

public sealed class UpdateCaseRequestValidator : AbstractValidator<UpdateCaseRequest>
{
    public UpdateCaseRequestValidator()
    {
        RuleFor(request => request.Title).NotEmpty().MaximumLength(SchemaLimits.Title);
        RuleFor(request => request.Description).MaximumLength(SchemaLimits.Description);
        RuleFor(request => request.ReferenceNumber).MaximumLength(64);
        RuleFor(request => request.Priority).IsInEnum();
        RuleFor(request => request.Tags).Must(CaseValidation.BeValidTags).WithMessage(CaseValidation.TagMessage);
        RuleFor(request => request.RowVersion).Must(CaseValidation.BeValidRowVersion)
            .WithMessage("A valid base64 row version is required.");
    }
}

public sealed class ChangeCaseStatusRequestValidator : AbstractValidator<ChangeCaseStatusRequest>
{
    public ChangeCaseStatusRequestValidator()
    {
        RuleFor(request => request.Status).IsInEnum();
        RuleFor(request => request.RowVersion).Must(CaseValidation.BeValidRowVersion)
            .WithMessage("A valid base64 row version is required.");
    }
}

public sealed class AssignInvestigatorRequestValidator : AbstractValidator<AssignInvestigatorRequest>
{
    public AssignInvestigatorRequestValidator()
    {
        RuleFor(request => request.InvestigatorId).GreaterThan(0);
        RuleFor(request => request.Notes).MaximumLength(1000);
    }
}

public sealed class CaseListQueryValidator : AbstractValidator<CaseListQuery>
{
    public CaseListQueryValidator()
    {
        RuleFor(query => query.WorkspaceId).GreaterThan(0).When(query => query.WorkspaceId.HasValue);
        RuleFor(query => query.Search).MaximumLength(200);
        RuleFor(query => query.Status).IsInEnum().When(query => query.Status.HasValue);
        RuleFor(query => query.Priority).IsInEnum().When(query => query.Priority.HasValue);
        RuleFor(query => query.InvestigatorId).GreaterThan(0).When(query => query.InvestigatorId.HasValue);
        RuleFor(query => query.Sort).Must(CaseValidation.BeValidSort)
            .WithMessage("Sort must be one of: created, updated, title, status.");
        RuleFor(query => query.Direction).Must(CaseValidation.BeValidDirection)
            .WithMessage("Direction must be 'asc' or 'desc'.");
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class CaseHistoryQueryValidator : AbstractValidator<CaseHistoryQuery>
{
    public CaseHistoryQueryValidator()
    {
        RuleFor(query => query.Action).IsInEnum().When(query => query.Action.HasValue);
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class WorkspaceHistoryQueryValidator : AbstractValidator<WorkspaceHistoryQuery>
{
    public WorkspaceHistoryQueryValidator()
    {
        RuleFor(query => query.EntityType).MaximumLength(50);
        RuleFor(query => query.Action).IsInEnum().When(query => query.Action.HasValue);
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class StartUploadRequestValidator : AbstractValidator<StartUploadRequest>
{
    public StartUploadRequestValidator(IOptions<StorageOptions> storageOptions)
    {
        ArgumentNullException.ThrowIfNull(storageOptions);

        var options = storageOptions.Value;

        RuleFor(request => request.FileName)
            .Must(fileName => UploadRules.HasAllowedExtension(
                UploadRules.SanitizeFileName(fileName), options.ParseAllowedExtensions()))
            .WithMessage(
                $"FileName must have an allowed extension: {string.Join(", ", options.ParseAllowedExtensions())}.");

        RuleFor(request => request.Description).MaximumLength(1000);
        RuleFor(request => request.SizeBytes)
            .InclusiveBetween(1L, options.MaxFileSizeBytes)
            .WithMessage($"SizeBytes must be between 1 and {options.MaxFileSizeBytes}.");
        RuleFor(request => request.ChunkSizeBytes)
            .InclusiveBetween(1, options.MaxChunkSizeBytes)
            .WithMessage($"ChunkSizeBytes must be between 1 and {options.MaxChunkSizeBytes}.");
        RuleFor(request => request.TotalChunks)
            .InclusiveBetween(1, 100_000)
            .Must((request, totalChunks) =>
                request.SizeBytes <= (long)request.ChunkSizeBytes * totalChunks &&
                request.SizeBytes > (long)request.ChunkSizeBytes * (totalChunks - 1))
            .WithMessage("TotalChunks must exactly cover SizeBytes with non-empty sequential chunks.");
        RuleFor(request => request.EvidenceType)
            .Must(value => value is (int)EvidenceType.MemoryDump or (int)EvidenceType.Other)
            .WithMessage("EvidenceType must be MemoryDump or Other.");
    }
}

public sealed class ChunkUploadRequestValidator : AbstractValidator<ChunkUploadRequest>
{
    public ChunkUploadRequestValidator(IOptions<StorageOptions> storageOptions)
    {
        ArgumentNullException.ThrowIfNull(storageOptions);

        RuleFor(request => request.Index).GreaterThanOrEqualTo(0);
        RuleFor(request => request.Chunk).NotNull().WithMessage("A chunk file is required.");
        RuleFor(request => request.Chunk!)
            .Must(file => file is { Length: > 0 } && file.Length <= storageOptions.Value.MaxChunkSizeBytes)
            .WithMessage($"The chunk must be non-empty and at most {storageOptions.Value.MaxChunkSizeBytes} bytes.")
            .When(request => request.Chunk is not null);
    }
}

public sealed class CompleteUploadRequestValidator : AbstractValidator<CompleteUploadRequest>
{
    public CompleteUploadRequestValidator()
    {
        RuleFor(request => request.ClientSha256)
            .Must(EvidenceValidation.BeSha256OrNull)
            .WithMessage("ClientSha256 must be 64 hexadecimal characters when supplied.");
    }
}

public sealed class EvidenceListQueryValidator : AbstractValidator<EvidenceListQuery>
{
    public EvidenceListQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum().When(query => query.Status.HasValue);
        RuleFor(query => query.Search).MaximumLength(256);
        RuleFor(query => query.EvidenceType)
            .Must(value => value is (int)EvidenceType.MemoryDump or (int)EvidenceType.Other)
            .WithMessage("EvidenceType must be MemoryDump or Other.")
            .When(query => query.EvidenceType.HasValue);
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class EvidenceCustodyQueryValidator : AbstractValidator<EvidenceCustodyQuery>
{
    public EvidenceCustodyQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class StartAnalysisRequestValidator : AbstractValidator<StartAnalysisRequest>
{
    public StartAnalysisRequestValidator()
    {
        RuleFor(request => request.Note).MaximumLength(2000);
    }
}

public sealed class AnalysisListQueryValidator : AbstractValidator<AnalysisListQuery>
{
    public AnalysisListQueryValidator()
    {
        RuleFor(query => query.Status)
            .Must(value => !value.HasValue || Enum.IsDefined(typeof(AnalysisRunStatus), value.Value))
            .WithMessage("Status must be a valid analysis run status.");
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class AnalysisResultsQueryValidator : AbstractValidator<AnalysisResultsQuery>
{
    public AnalysisResultsQueryValidator()
    {
        RuleFor(query => query.ArtifactType)
            .Must(value => !value.HasValue || Enum.IsDefined(typeof(NormalizedArtifactType), value.Value))
            .WithMessage("ArtifactType must be a valid normalized artifact type.");
        RuleFor(query => query.Search).MaximumLength(256);
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class CaseFindingListQueryValidator : AbstractValidator<CaseFindingListQuery>
{
    public CaseFindingListQueryValidator()
    {
        RuleFor(query => query.VerificationStatus)
            .Must(value => !value.HasValue || value.Value is >= 0 and <= 2)
            .WithMessage("VerificationStatus must be 0 (pending), 1 (confirmed) or 2 (false positive).");
        RuleFor(query => query.Severity)
            .Must(value => !value.HasValue || Enum.IsDefined(typeof(FindingSeverity), value.Value))
            .WithMessage("Severity must be a valid finding severity.");
        RuleFor(query => query.AnalysisRunId).GreaterThan(0).When(query => query.AnalysisRunId.HasValue);
        RuleFor(query => query.Search).MaximumLength(256);
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class ReviewFindingRequestValidator : AbstractValidator<ReviewFindingRequest>
{
    public ReviewFindingRequestValidator()
    {
        RuleFor(request => request.VerificationStatus).InclusiveBetween(0, 2);
        RuleFor(request => request.Note).MaximumLength(2000);
    }
}

public sealed class ArtifactListQueryValidator : AbstractValidator<ArtifactListQuery>
{
    public ArtifactListQueryValidator()
    {
        RuleFor(query => query.ArtifactType)
            .Must(value => !value.HasValue || Enum.IsDefined(typeof(NormalizedArtifactType), value.Value))
            .WithMessage("ArtifactType must be a valid normalized artifact type.");
        RuleFor(query => query.Search).MaximumLength(256);
        RuleFor(query => query.Page).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}

public sealed class SendAssistantMessageRequestValidator : AbstractValidator<SendAssistantMessageRequest>
{
    public SendAssistantMessageRequestValidator()
    {
        RuleFor(request => request.Content).NotEmpty().MaximumLength(2000);
        RuleFor(request => request.ConversationId).GreaterThan(0).When(request => request.ConversationId.HasValue);
    }
}

public sealed class GenerateReportRequestValidator : AbstractValidator<GenerateReportRequest>
{
    public GenerateReportRequestValidator()
    {
        RuleFor(request => request.ReportType).InclusiveBetween(0, 1);
        RuleFor(request => request.Title).MaximumLength(300);
    }
}

public sealed class SearchQueryValidator : AbstractValidator<SearchQuery>
{
    public SearchQueryValidator()
    {
        RuleFor(query => query.Q).MaximumLength(200);
        RuleFor(query => query.Limit).InclusiveBetween(1, 20);
    }
}

internal static class CaseValidation
{
    internal const int MaxTags = 10;
    internal const int MaxTagLength = 30;
    internal const int MaxAssignees = 20;

    internal const string TagMessage =
        "Use at most 10 tags of 1-30 characters each; tags must be unique.";

    internal static bool BeValidTags(IReadOnlyList<string>? tags)
    {
        if (tags is null || tags.Count == 0)
        {
            return true;
        }

        if (tags.Count > MaxTags)
        {
            return false;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var tag in tags)
        {
            if (string.IsNullOrWhiteSpace(tag) ||
                tag.Length > MaxTagLength ||
                tag.Trim().Length == 0 ||
                !seen.Add(tag.Trim()))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool BeValidIds(IReadOnlyList<int>? ids) =>
        ids is null ||
        (ids.Count <= MaxAssignees &&
         ids.All(id => id > 0) &&
         ids.Distinct().Count() == ids.Count);

    internal static bool BeValidRowVersion(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        Span<byte> buffer = stackalloc byte[64];
        return Convert.TryFromBase64String(value, buffer, out var written) && written == 8;
    }

    internal static bool BeValidSort(string? value) =>
        string.IsNullOrWhiteSpace(value) ||
        value.Trim().ToLowerInvariant() is "created" or "updated" or "title" or "status";

    internal static bool BeValidDirection(string? value) =>
        string.IsNullOrWhiteSpace(value) ||
        value.Trim().ToLowerInvariant() is "asc" or "desc";
}

internal static class EvidenceValidation
{
    internal static bool BeSha256OrNull(string? value) =>
        value is null || (value.Length == 64 && value.All(Uri.IsHexDigit));
}
