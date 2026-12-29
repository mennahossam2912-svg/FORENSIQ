namespace ForensIQ.Core.Abstractions;

/// <summary>
/// Transport-neutral email message. The prototype writes messages to a protected local drop folder
/// instead of contacting a real mail provider.
/// </summary>
public sealed record EmailMessage(
    string ToAddress,
    string? ToName,
    string Subject,
    string BodyText);
