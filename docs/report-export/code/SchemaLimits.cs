namespace ForensIQ.Core.Entities;

/// <summary>
/// Shared column limits. Values are referenced by the Fluent configurations so the database schema
/// and the API validation rules cannot drift apart.
/// </summary>
public static class SchemaLimits
{
    public const int Email = 320;
    public const int Name = 200;
    public const int Title = 300;
    public const int ShortText = 500;
    public const int Description = 4000;
    public const int LongText = 8000;
    public const int Url = 1000;
    public const int FileName = 512;
    public const int StorageName = 255;
    public const int Hash = 64;
    public const int TokenHash = 128;
    public const int IpAddress = 45;
    public const int UserAgent = 512;
    public const int CorrelationId = 100;
    public const int Version = 50;
    public const int TechniqueId = 20;
    public const int PasswordHash = 512;
}
