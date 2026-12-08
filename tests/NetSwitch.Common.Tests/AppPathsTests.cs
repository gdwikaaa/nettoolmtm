using NetSwitch.Common.Health;
using NetSwitch.Core.Models;

namespace NetSwitch.Common.Tests;

public sealed class AppPathsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "NetSwitchTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_PortableWritable_UsesPortableFolder()
    {
        string portable = Path.Combine(_root, "data");
        string fallback = Path.Combine(_root, "appdata");

        AppPaths paths = AppPaths.Resolve(portable, fallback);

        Assert.True(paths.IsPortable);
        Assert.Equal(portable, paths.DataDirectory);
        Assert.Equal(Path.Combine(portable, "logs"), paths.LogsDirectory);
        Assert.Equal(Path.Combine(portable, "templates.json"), paths.TemplatesFile);
        Assert.Empty(Directory.GetFiles(portable)); // probe file was cleaned up
    }

    [Fact]
    public void Resolve_PortableNotWritable_FallsBack()
    {
        // A file named "blocker" makes "blocker\data" impossible to create.
        Directory.CreateDirectory(_root);
        string blocker = Path.Combine(_root, "blocker");
        File.WriteAllText(blocker, "");
        string fallback = Path.Combine(_root, "appdata");

        AppPaths paths = AppPaths.Resolve(Path.Combine(blocker, "data"), fallback);

        Assert.False(paths.IsPortable);
        Assert.Equal(fallback, paths.DataDirectory);
    }

    [Fact]
    public async Task LogHealthCheck_WritableFolder_IsOk()
    {
        AppPaths paths = AppPaths.Resolve(Path.Combine(_root, "data"), Path.Combine(_root, "appdata"));

        HealthResult result = await new LogHealthCheck(paths).CheckAsync();

        Assert.Equal(HealthStatus.Ok, result.Status);
        Assert.Equal("LOG", result.ModuleName);
    }
}
