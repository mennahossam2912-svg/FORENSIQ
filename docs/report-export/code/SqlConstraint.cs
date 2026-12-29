namespace ForensIQ.Infrastructure.Persistence.Configurations;

/// <summary>
/// Builds SQL Server CHECK constraints that pin an enum column to the values declared in C#.
/// Enums are persisted as strings (never integers) so the database is self-describing.
/// </summary>
internal static class SqlConstraint
{
    public static string EnumIn<TEnum>(string columnName)
        where TEnum : struct, Enum
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnName);

        var names = Enum.GetNames<TEnum>()
            .OrderBy(name => name, StringComparer.Ordinal)
            .Select(name => "'" + name + "'");

        return $"[{columnName}] IN ({string.Join(", ", names)})";
    }

    public static string NonNegative(string columnName) => $"[{columnName}] >= 0";

    public static string Between(string columnName, int min, int max) =>
        $"[{columnName}] BETWEEN {min} AND {max}";
}

/// <summary>Global converter that guarantees DateTime values are read and written as UTC.</summary>
internal sealed class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            value => value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
                : value.ToUniversalTime(),
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
    {
    }
}
