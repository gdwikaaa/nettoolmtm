using NetSwitch.Common.Settings;
using NetSwitch.Core.Logging;

namespace NetSwitch.Common.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "NetSwitchTests", Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Load_NoFile_ReturnsDefaults()
    {
        AppSettings settings = new SettingsStore(FilePath, NullAppLogger.Instance).Load();

        Assert.Null(settings.LastAdapterAlias);
        Assert.False(settings.ShowAllAdapters);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = new SettingsStore(FilePath, NullAppLogger.Instance);

        Assert.True(store.Save(new AppSettings { LastAdapterAlias = "Ethernet 2", ShowAllAdapters = true }));
        AppSettings loaded = store.Load();

        Assert.Equal("Ethernet 2", loaded.LastAdapterAlias);
        Assert.True(loaded.ShowAllAdapters);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{ this is not json");

        AppSettings settings = new SettingsStore(FilePath, NullAppLogger.Instance).Load();

        Assert.Null(settings.LastAdapterAlias);
    }
}
