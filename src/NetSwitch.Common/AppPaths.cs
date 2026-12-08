namespace NetSwitch.Common;

/// <summary>
/// Where NetSwitch keeps its files. Portable first: a "data" folder next to NetSwitch.exe,
/// so copying the folder to another laptop brings the templates along.
/// If that folder is not writable, falls back to %APPDATA%\NetSwitch.
/// All modules get their paths from here — never build data paths yourself.
/// </summary>
public sealed class AppPaths
{
    private AppPaths(string dataDirectory, bool isPortable)
    {
        DataDirectory = dataDirectory;
        IsPortable = isPortable;
    }

    public string DataDirectory { get; }

    /// <summary>True = data folder next to the exe; false = %APPDATA% fallback.</summary>
    public bool IsPortable { get; }

    public string LogsDirectory => Path.Combine(DataDirectory, "logs");
    public string SnapshotsDirectory => Path.Combine(DataDirectory, "snapshots");
    public string TemplatesFile => Path.Combine(DataDirectory, "templates.json");

    /// <summary>Per-machine settings (e.g. last selected adapter). Not shared via templates.</summary>
    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    /// <summary>Default locations: &lt;exe folder&gt;\data, fallback %APPDATA%\NetSwitch.</summary>
    public static AppPaths CreateDefault() =>
        Resolve(
            portableDirectory: Path.Combine(AppContext.BaseDirectory, "data"),
            fallbackDirectory: Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NetSwitch"));

    /// <summary>Picks the portable folder when writable, otherwise the fallback.</summary>
    public static AppPaths Resolve(string portableDirectory, string fallbackDirectory) =>
        CanWriteTo(portableDirectory)
            ? new AppPaths(portableDirectory, isPortable: true)
            : new AppPaths(fallbackDirectory, isPortable: false);

    /// <summary>Creates the folder if needed and tries to write + delete a small probe file.</summary>
    public static bool CanWriteTo(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            string probe = Path.Combine(directory, $".write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
