using System.Text.Json;
using NetSwitch.Core.Logging;

namespace NetSwitch.Common.Settings;

/// <summary>Per-machine settings (settings.json). NOT part of templates, because these differ per laptop.</summary>
public sealed record AppSettings
{
    /// <summary>Adapter selected last time on this machine, e.g. "Ethernet 2".</summary>
    public string? LastAdapterAlias { get; init; }

    /// <summary>Show virtual/Wi-Fi adapters too (checkbox in MainForm).</summary>
    public bool ShowAllAdapters { get; init; }
}

/// <summary>
/// Loads/saves settings.json. A missing or broken file never stops the app:
/// Load() then returns defaults and logs a warning.
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _filePath;
    private readonly IAppLogger _logger;

    public SettingsStore(string filePath, IAppLogger logger)
    {
        _filePath = filePath;
        _logger = logger;
    }

    public AppSettings Load()
    {
        if (!File.Exists(_filePath))
        {
            return new AppSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_filePath), JsonOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            _logger.Warn(LogTags.Log, $"settings.json unreadable, using defaults: {ex.Message}");
            return new AppSettings();
        }
    }

    /// <summary>Writes to a .tmp file first, then replaces the real file — a crash mid-write cannot corrupt it.</summary>
    public bool Save(AppSettings settings)
    {
        string tempPath = _filePath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tempPath, _filePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Warn(LogTags.Log, $"settings.json could not be saved: {ex.Message}");
            return false;
        }
    }
}
