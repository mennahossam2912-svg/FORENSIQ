using System.Globalization;
using System.Text;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ForensIQ.Infrastructure.Email;

/// <summary>
/// Development-only <see cref="IEmailSender"/>: writes each message to a protected local drop folder
/// instead of contacting a mail provider. The message body can contain a single-use token, so it is
/// never written to the application log; only the random file name is logged.
/// </summary>
public sealed partial class FileEmailDropSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<FileEmailDropSender> _logger;
    private readonly string _rootPath;

    public FileEmailDropSender(
        IOptions<EmailOptions> options,
        IHostEnvironment hostEnvironment,
        IClock clock,
        ILogger<FileEmailDropSender> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options.Value;
        _clock = clock;
        _logger = logger;

        var configured = string.IsNullOrWhiteSpace(_options.DropPath) ? "App_Data/mail" : _options.DropPath;
        _rootPath = Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(hostEnvironment.ContentRootPath, configured);
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var dayFolder = Path.Combine(
            _rootPath,
            _clock.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture));

        Directory.CreateDirectory(dayFolder);

        var fileName = Guid.NewGuid().ToString("N") + ".txt";
        var fullPath = Path.Combine(dayFolder, fileName);

        var body = new StringBuilder()
            .Append("From: ").Append(Sanitize(_options.FromName)).Append(" <").Append(Sanitize(_options.FromAddress)).AppendLine(">")
            .Append("To: ").Append(Sanitize(message.ToName ?? string.Empty)).Append(" <").Append(Sanitize(message.ToAddress)).AppendLine(">")
            .Append("Subject: ").Append(Sanitize(message.Subject)).AppendLine()
            .Append("Date: ").Append(_clock.UtcNow.ToString("u", CultureInfo.InvariantCulture)).AppendLine()
            .AppendLine()
            .AppendLine(message.BodyText)
            .ToString();

        await File.WriteAllTextAsync(fullPath, body, Encoding.UTF8, cancellationToken).ConfigureAwait(false);

        LogEmailWritten(_logger, fileName);
    }

    [LoggerMessage(
        EventId = 1201,
        Level = LogLevel.Information,
        Message = "Development email written to the local drop folder as {FileName}.")]
    private static partial void LogEmailWritten(ILogger logger, string fileName);

    private static string Sanitize(string value) =>
        value.Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);
}
