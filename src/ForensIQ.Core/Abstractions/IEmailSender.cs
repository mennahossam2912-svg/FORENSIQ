namespace ForensIQ.Core.Abstractions;

/// <summary>
/// Sends transactional email. Implementations must never log the message body or any token it
/// contains. The default implementation writes a file to a protected local folder for development.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
