using System.Text.Json;

namespace DisplayBudget;

/// <summary>Small JSON file in %LOCALAPPDATA%\DisplayBudget\settings.json. Missing or corrupt files just fall back to defaults.</summary>
public sealed class AppSettings
{
    public Dictionary<string, string> LinkByMonitor { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>
    /// Monitors for which the user explicitly allowed DSC. Windows cannot report whether a monitor supports
    /// Display Stream Compression, so anything not listed here is budgeted uncompressed (No DSC on).
    /// </summary>
    public Dictionary<string, bool> DscAllowedByMonitor { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string Priority { get; set; } = "color";
    public double DscRatio { get; set; } = 3.0;
    public double AudioMbps { get; set; } = 0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string Directory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DisplayBudget");

    public static string FilePath => Path.Combine(Directory, "settings.json");

    public static AppSettings Load() => LoadFrom(FilePath);

    public static AppSettings LoadFrom(string path)
    {
        try
        {
            if (!File.Exists(path)) return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions) ?? new AppSettings();
            settings.LinkByMonitor = new Dictionary<string, string>(settings.LinkByMonitor ?? [], StringComparer.OrdinalIgnoreCase);
            settings.DscAllowedByMonitor = new Dictionary<string, bool>(settings.DscAllowedByMonitor ?? [], StringComparer.OrdinalIgnoreCase);
            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save() => SaveTo(FilePath);

    public void SaveTo(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Preferences are a convenience; never let a read-only profile break the app.
        }
    }

    /// <summary>True only when the user explicitly allowed DSC for this monitor. Defaults to false.</summary>
    public bool IsDscAllowed(string monitorKey) =>
        !string.IsNullOrEmpty(monitorKey) && DscAllowedByMonitor.TryGetValue(monitorKey, out bool allowed) && allowed;

    public void SetDscAllowed(string monitorKey, bool allowed)
    {
        if (string.IsNullOrEmpty(monitorKey)) return;
        if (allowed) DscAllowedByMonitor[monitorKey] = true;
        else DscAllowedByMonitor.Remove(monitorKey);
    }

    public OptimizationPriority GetPriority() =>
        string.Equals(Priority, "refresh", StringComparison.OrdinalIgnoreCase)
            ? OptimizationPriority.MaxRefresh
            : OptimizationPriority.ColorAccuracy;

    public void SetPriority(OptimizationPriority priority) =>
        Priority = priority == OptimizationPriority.MaxRefresh ? "refresh" : "color";
}
