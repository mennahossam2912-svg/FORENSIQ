using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ForensIQ.Infrastructure.Persistence;

/// <summary>
/// Design-time factory used by <c>dotnet ef</c>. The connection string must come from the
/// <c>ConnectionStrings__DefaultConnection</c> environment variable so that no credential is ever
/// stored in source control.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set the ConnectionStrings__DefaultConnection environment variable (for example via " +
                "a local .env file or shell session) before running dotnet ef commands.");
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new AppDbContext(options);
    }
}
