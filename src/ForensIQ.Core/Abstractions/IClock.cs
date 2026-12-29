namespace ForensIQ.Core.Abstractions;

/// <summary>
/// Abstraction over the system clock so that time-dependent behaviour can be tested deterministically.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
