using ForensIQ.Core.Abstractions;

namespace ForensIQ.Infrastructure.Time;

/// <summary>System-clock implementation of <see cref="IClock"/>.</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
