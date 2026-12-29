using FluentAssertions;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Tests.Database;

/// <summary>
/// Fails when the EF Core model and <c>docs/erd.md</c> drift apart. The document is the human-readable
/// ERD; this test keeps it honest for tables and foreign keys (name, columns, principal and delete rule).
/// </summary>
public sealed class ErdDocumentationTests
{
    [Fact]
    public void Erd_document_lists_exactly_the_model_tables()
    {
        using var context = CreateContext();

        var modelTables = context.Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .Where(name => name is not null)
            .Select(name => name!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        var documentedTables = ReadSection("## Tables", 2)
            .Where(row => !IsHeaderOrSeparator(row))
            .Select(row => row[0])
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        documentedTables.Should().BeEquivalentTo(modelTables);
    }

    [Fact]
    public void Erd_document_lists_exactly_the_model_foreign_keys()
    {
        using var context = CreateContext();

        var modelForeignKeys = context.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetForeignKeys())
            .Select(fk => string.Join(
                '|',
                fk.GetConstraintName(),
                fk.DeclaringEntityType.GetTableName(),
                fk.Properties[0].GetColumnName(),
                fk.PrincipalEntityType.GetTableName(),
                fk.PrincipalKey.Properties[0].GetColumnName(),
                MapDeleteBehavior(fk.DeleteBehavior)))
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();

        var documentedForeignKeys = ReadSection("## Foreign keys", 6)
            .Where(row => !IsHeaderOrSeparator(row))
            .Select(row => string.Join('|', row))
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();

        documentedForeignKeys.Should().BeEquivalentTo(modelForeignKeys);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                "Server=(localdb)\\MSSQLLocalDB;Database=ForensIQ.ModelOnly;Trusted_Connection=True;" +
                "TrustServerCertificate=True;Connect Timeout=1")
            .Options;

        return new AppDbContext(options);
    }

    private static string MapDeleteBehavior(DeleteBehavior behavior) => behavior switch
    {
        DeleteBehavior.Cascade => "CASCADE",
        DeleteBehavior.Restrict => "NO_ACTION",
        DeleteBehavior.NoAction => "NO_ACTION",
        DeleteBehavior.SetNull => "SET_NULL",
        DeleteBehavior.ClientCascade => "NO_ACTION",
        _ => behavior.ToString().ToUpperInvariant(),
    };

    private static bool IsHeaderOrSeparator(string[] row) =>
        row.Length == 0 ||
        row[0] is "Table" or "Constraint" ||
        row.All(cell => cell.Length > 0 && cell.All(character => character == '-'));

    /// <summary>Reads pipe-table rows under a level-2 heading until the next level-2 heading.</summary>
    private static IEnumerable<string[]> ReadSection(string heading, int expectedColumns)
    {
        var file = LocateErdDocument();
        var lines = File.ReadAllLines(file);
        var start = Array.FindIndex(lines, line => line.Trim() == heading);
        start.Should().BeGreaterThanOrEqualTo(0, $"{heading} must exist in docs/erd.md");

        for (var index = start + 1; index < lines.Length; index++)
        {
            var line = lines[index].Trim();

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                yield break;
            }

            if (!line.StartsWith('|'))
            {
                continue;
            }

            var cells = line.Trim('|')
                .Split('|')
                .Select(cell => cell.Trim())
                .ToArray();

            cells.Should().HaveCount(expectedColumns, $"the row '{line}' must match the documented table shape");
            yield return cells;
        }
    }

    private static string LocateErdDocument()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "docs", "erd.md");

            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("docs/erd.md was not found above the test output directory.");
    }
}
