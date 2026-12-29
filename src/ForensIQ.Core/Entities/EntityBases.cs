namespace ForensIQ.Core.Entities;

/// <summary>
/// Base type for aggregate tables that use a 32-bit surrogate identity key.
/// </summary>
public abstract class Entity
{
    public int Id { get; set; }
}

/// <summary>
/// Base type for append-only, high-volume log tables that use a 64-bit surrogate identity key.
/// </summary>
public abstract class LongEntity
{
    public long Id { get; set; }
}
