using System.ComponentModel.DataAnnotations;

namespace ForensIQ.Core.Configuration;

/// <summary>In-process worker settings for Phase 6 analysis jobs.</summary>
public sealed class AnalysisOptions
{
    public const string SectionName = "Analysis";

    public const string DefaultPlugins =
        "windows.pslist.PsList,windows.netscan.NetScan,windows.modules.Modules,windows.registry.UserAssist,windows.svcscan.SvcScan,windows.driverscan.DriverScan";

    public bool WorkerEnabled { get; set; } = true;

    [Range(1, 3600)]
    public int PollIntervalSeconds { get; set; } = 2;

    [MaxLength(2000)]
    public string Plugins { get; set; } = DefaultPlugins;

    public IReadOnlyList<string> ParsePlugins()
    {
        var values = (Plugins ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .Take(20)
            .ToArray();

        return values.Length == 0 ? [DefaultPlugins.Split(',').First()] : values;
    }
}
