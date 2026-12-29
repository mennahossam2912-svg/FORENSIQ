using System.Globalization;
using FluentAssertions;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;
using Xunit.Abstractions;

namespace ForensIQ.Tests.Database;

/// <summary>
/// Optional Docker/Testcontainers verification of the SQL Server migration. Docker is unavailable on
/// the phase 2 build machine, so this test is opt-in: set <c>FORENSIQ_DOCKER_TESTS=1</c> and have a
/// running Docker daemon. Without the flag it is a documented no-op, never a claimed success.
/// </summary>
public sealed class SqlServerContainerTests
{
    private readonly ITestOutputHelper output;

    public SqlServerContainerTests(ITestOutputHelper output)
    {
        this.output = output;
    }

    [Fact]
    public async Task Migration_applies_to_a_disposable_sql_server_container()
    {
        if (Environment.GetEnvironmentVariable("FORENSIQ_DOCKER_TESTS") != "1")
        {
            output.WriteLine("Skipped: set FORENSIQ_DOCKER_TESTS=1 with a running Docker daemon to enable.");
            return;
        }

        await using var container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

        await container.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(container.GetConnectionString(), sql => sql.CommandTimeout(120))
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();

        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sys.tables";
        var tableCount = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);

        tableCount.Should().Be(34);

        (await db.Database.GetAppliedMigrationsAsync()).Should().ContainSingle();
    }
}
