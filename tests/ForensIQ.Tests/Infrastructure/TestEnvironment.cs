using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace ForensIQ.Tests.Infrastructure;

/// <summary>
/// Sets deterministic, non-secret test configuration before any host is created. Values live only
/// in the test process; the signing key is generated at runtime and never committed.
/// </summary>
internal static class TestEnvironment
{
    internal const string JwtIssuer = "ForensIQ.Tests";
    internal const string JwtAudience = "ForensIQ.Tests.Users";

    internal static string JwtSigningKey { get; private set; } = string.Empty;

    internal static string StorageRoot { get; private set; } = string.Empty;

    [ModuleInitializer]
    internal static void Initialize()
    {
        JwtSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        StorageRoot = Path.Combine(Path.GetTempPath(), "forensiq-tests-" + Guid.NewGuid().ToString("N"));

        Set("ASPNETCORE_ENVIRONMENT", "Testing");
        Set("AllowedHosts", "localhost;127.0.0.1");
        Set(
            "ConnectionStrings__DefaultConnection",
            "Server=localhost,1433;Database=ForensIQ.Tests;User Id=sa;TrustServerCertificate=True;Connect Timeout=1");
        Set("Jwt__Issuer", JwtIssuer);
        Set("Jwt__Audience", JwtAudience);
        Set("Jwt__SigningKey", JwtSigningKey);
        Set("Cors__AllowedOrigins", "https://localhost:5173");
        Set("Storage__RootPath", StorageRoot);
        Set("Storage__SweepEnabled", "false");
        Set("Email__DropPath", Path.Combine(StorageRoot, "mail"));
        Set("RateLimiting__PermitLimit", "1000");
        Set("RateLimiting__WindowSeconds", "60");
        Set("RateLimiting__AuthPermitLimit", "1000");
        Set("RateLimiting__AuthWindowSeconds", "60");
        Set("Integrations__Volatility__Mode", "Mock");
        Set("Integrations__Ai__Mode", "Mock");
        Set("Serilog__MinimumLevel__Default", "Warning");
    }

    private static void Set(string name, string value) => Environment.SetEnvironmentVariable(name, value);
}
