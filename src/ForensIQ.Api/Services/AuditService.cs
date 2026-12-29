using System.Globalization;
using System.Text.Json;
using ForensIQ.Api.Middleware;
using ForensIQ.Api.Security;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;

namespace ForensIQ.Api.Services;

/// <summary>
/// Adds append-only audit rows to the current unit of work. Callers must pass only non-secret
/// metadata: never passwords, tokens, hashes of tokens, evidence content or AI prompts.
/// </summary>
public sealed class AuditService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public AuditService(
        AppDbContext db,
        IHttpContextAccessor httpContextAccessor,
        ICurrentUser currentUser,
        IClock clock)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
        _currentUser = currentUser;
        _clock = clock;
    }

    public void Record(
        AuditAction action,
        int? workspaceId,
        int? userId,
        string entityType,
        string? entityId,
        object? details = null)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var ipAddress = httpContext?.Connection.RemoteIpAddress?.ToString();
        var userAgent = httpContext?.Request.Headers.UserAgent.ToString();

        _db.AuditLogs.Add(new AuditLog
        {
            WorkspaceId = workspaceId,
            UserId = userId ?? _currentUser.UserId,
            AuditAction = action,
            EntityType = entityType,
            EntityId = entityId,
            CorrelationId = httpContext is null ? null : CorrelationIdMiddleware.GetCorrelationId(httpContext),
            IpAddress = Truncate(ipAddress, 45),
            UserAgent = Truncate(userAgent, 512),
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details, JsonOptions),
            CreatedAtUtc = _clock.UtcNow.UtcDateTime,
        });
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Length <= maxLength
            ? value
            : value[..maxLength];
    }
}
