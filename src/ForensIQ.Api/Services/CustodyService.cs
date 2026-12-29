using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;

namespace ForensIQ.Api.Services;

/// <summary>
/// Adds append-only chain-of-custody rows to the current unit of work. Callers persist them with the
/// same <c>SaveChangesAsync</c> as the action that caused the entry.
/// </summary>
public sealed class CustodyService
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IClock _clock;

    public CustodyService(
        AppDbContext db,
        IHttpContextAccessor httpContextAccessor,
        IClock clock)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
        _clock = clock;
    }

    public void Record(
        int evidenceId,
        CustodyAction action,
        int? performedByUserId,
        string? evidenceHash,
        string? details,
        Evidence? evidence = null)
    {
        var ipAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

        var entry = new EvidenceCustodyLog
        {
            EvidenceId = evidenceId,
            CustodyAction = action,
            PerformedByUserId = performedByUserId,
            EvidenceHash = Truncate(evidenceHash, 64),
            Details = Truncate(details, 1000),
            IpAddress = Truncate(ipAddress, 45),
            CreatedAtUtc = _clock.UtcNow.UtcDateTime,
        };

        if (evidence is not null)
        {
            entry.Evidence = evidence;
        }

        _db.EvidenceCustodyLogs.Add(entry);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
