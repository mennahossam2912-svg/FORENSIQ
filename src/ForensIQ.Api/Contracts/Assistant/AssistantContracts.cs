namespace ForensIQ.Api.Contracts.Assistant;

public sealed record AssistantConversationItem(
    int ConversationId,
    string Title,
    string Provider,
    string Model,
    int MessageCount,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record AssistantMessageItem(
    int MessageId,
    int SequenceNumber,
    string Role,
    string Content,
    IReadOnlyList<string> EvidenceReferences,
    DateTime CreatedAtUtc);

public sealed record AssistantConversationDetail(
    int ConversationId,
    string Title,
    string Provider,
    string Model,
    DateTime CreatedAtUtc,
    IReadOnlyList<AssistantMessageItem> Messages);

public sealed record SendAssistantMessageRequest
{
    public string Content { get; init; } = string.Empty;

    /// <summary>Existing conversation to continue; null starts a new one.</summary>
    public int? ConversationId { get; init; }
}

public sealed record SendAssistantMessageResponse(
    int ConversationId,
    string Provider,
    string Model,
    AssistantMessageItem UserMessage,
    AssistantMessageItem AssistantMessage);
