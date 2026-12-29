using ForensIQ.Infrastructure.Persistence;
using ForensIQ.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Seeder;

/// <summary>
/// Command-line entry point for the demo data seeder. The seeder is never invoked by the API and
/// never runs migrations implicitly: <c>--migrate</c> must be passed explicitly.
/// </summary>
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        SeedOptions options;
        try
        {
            options = SeedOptions.Parse(args);
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine(exception.Message);
            PrintHelp();
            return 2;
        }

        if (options.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? "Development";

        if (string.Equals(environment, "Production", StringComparison.OrdinalIgnoreCase)
            && !options.AllowProduction)
        {
            Console.Error.WriteLine(
                "Refusing to seed in Production. Re-run with --allow-production only if this is intentional.");
            return 2;
        }

        var connectionString = options.ConnectionString
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.Error.WriteLine(
                "No connection string. Set ConnectionStrings__DefaultConnection or pass --connection.");
            return 2;
        }

        var storageRoot = Environment.GetEnvironmentVariable("Storage__RootPath");
        if (string.IsNullOrWhiteSpace(storageRoot))
        {
            storageRoot = Path.Combine(Environment.CurrentDirectory, "storage");
        }

        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var db = new AppDbContext(dbOptions);

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        try
        {
            if (options.ApplyMigrations)
            {
                Console.WriteLine("Applying pending migrations...");
                await db.Database.MigrateAsync(cancellation.Token).ConfigureAwait(false);
            }

            if (!await db.Database.CanConnectAsync(cancellation.Token).ConfigureAwait(false))
            {
                Console.Error.WriteLine(
                    "Cannot reach the database. Create it first with --migrate or apply database/forensiq-schema.sql.");
                return 1;
            }

            var storage = new LocalEvidenceStorage(storageRoot);
            return await SeedRunner
                .RunAsync(db, storage, Console.Out, cancellation.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Seeding cancelled.");
            return 130;
        }
        catch (Exception exception)
        {
            // Never print the connection string or a full stack trace with configuration values.
            Console.Error.WriteLine($"Seeding failed: {exception.Message}");
            return 1;
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine(
            """
            ForensIQ demo seeder

            Usage:
              dotnet run --project src/ForensIQ.Seeder -- [options]

            Options:
              --connection <value>   SQL Server connection string. Defaults to
                                     ConnectionStrings__DefaultConnection.
              --migrate              Apply EF Core migrations before seeding (explicit opt-in).
              --allow-production     Permit seeding when ASPNETCORE_ENVIRONMENT=Production.
              --help                 Show this help.

            Demo accounts (fake, local development only):
              supervisor@forensiq.local   / ForensIQ!Demo2026
              investigator@forensiq.local / ForensIQ!Demo2026
              analyst@forensiq.local      / ForensIQ!Demo2026

            Storage root: Storage__RootPath, otherwise ./storage in the current directory.
            """);
    }
}

internal sealed record SeedOptions(
    string? ConnectionString,
    bool ApplyMigrations,
    bool AllowProduction,
    bool ShowHelp)
{
    public static SeedOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? connectionString = null;
        var applyMigrations = false;
        var allowProduction = false;
        var showHelp = false;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];

            switch (argument)
            {
                case "--connection":
                    if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                    {
                        throw new ArgumentException("--connection requires a value.");
                    }

                    connectionString = args[++index];
                    break;
                case "--migrate":
                    applyMigrations = true;
                    break;
                case "--allow-production":
                    allowProduction = true;
                    break;
                case "--help":
                case "-h":
                    showHelp = true;
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {argument}");
            }
        }

        return new SeedOptions(connectionString, applyMigrations, allowProduction, showHelp);
    }
}
