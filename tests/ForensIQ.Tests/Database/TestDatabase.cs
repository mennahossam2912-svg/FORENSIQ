using ForensIQ.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Tests.Database;

/// <summary>
/// Creates a disposable SQL Server database for integration tests. Tests are skipped (no-op) unless
/// <c>FORENSIQ_TEST_SQLSERVER_CONNECTION</c> points at a server the test process may create databases on.
/// The connection string is never logged or committed.
/// </summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly string adminConnectionString;
    private readonly string databaseConnectionString;
    private readonly string databaseName;

    private TestDatabase(string adminConnectionString, string databaseConnectionString, string databaseName)
    {
        this.adminConnectionString = adminConnectionString;
        this.databaseConnectionString = databaseConnectionString;
        this.databaseName = databaseName;
    }

    public static string? ConfiguredConnectionString =>
        Environment.GetEnvironmentVariable("FORENSIQ_TEST_SQLSERVER_CONNECTION");

    /// <summary>Connection string for the disposable database, without pooling.</summary>
    public string ConnectionString => databaseConnectionString;

    public static async Task<TestDatabase?> CreateAsync()
    {
        var configured = ConfiguredConnectionString;

        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        var builder = new SqlConnectionStringBuilder(configured)
        {
            InitialCatalog = "master",
            ConnectTimeout = 60,
        };

        var adminConnectionString = builder.ConnectionString;
        var databaseName = "ForensIQ_Test_" + Guid.NewGuid().ToString("N");

        await using (var connection = new SqlConnection(adminConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync();
        }

        builder.InitialCatalog = databaseName;
        builder.Pooling = false;

        return new TestDatabase(adminConnectionString, builder.ConnectionString, databaseName);
    }

    public AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(databaseConnectionString, sql => sql.CommandTimeout(120))
            .Options;

        return new AppDbContext(options);
    }

    public async ValueTask DisposeAsync()
    {
        SqlConnection.ClearAllPools();

        await using var connection = new SqlConnection(adminConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"IF DB_ID(N'{databaseName}') IS NOT NULL " +
            $"BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
            $"DROP DATABASE [{databaseName}]; END";
        await command.ExecuteNonQueryAsync();
    }
}
