using NetSwitch.Core;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Validation;

namespace NetSwitch.Templates.Tests;

/// <summary>Every test gets its own temp folder; IDisposable.Dispose removes it afterwards.</summary>
public sealed class TemplateRepositoryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"netswitch-tpl-{Guid.NewGuid():N}");
    private readonly string _file;
    private readonly string _backup;

    public TemplateRepositoryTests()
    {
        Directory.CreateDirectory(_directory);
        _file = Path.Combine(_directory, "templates.json");
        _backup = Path.Combine(_directory, "templates.bak.json");
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private TemplateRepository Create() => new(_file, NullAppLogger.Instance);

    private static NetworkTemplate Sample(string name) => new() { Name = name, IpAddress = "10.0.0.2" };

    [Fact]
    public async Task FirstStart_CreatesValidSamples()
    {
        Result<IReadOnlyList<NetworkTemplate>> result = await Create().LoadAsync();

        Assert.Equal(3, result.Value!.Count);
        Assert.True(File.Exists(_file));
        Assert.All(result.Value, t => Assert.Empty(new TemplateValidator().Validate(t, result.Value)));
    }

    [Fact]
    public async Task SaveThenLoad_KeepsEverything()
    {
        var template = new NetworkTemplate
        {
            Name = "Kantor & <Lab> é", Group = "G", Description = "D", IpAddress = "10.0.0.2", PrefixLength = 30, Gateway = "10.0.0.1",
            Dns1 = "8.8.8.8", Dns2 = "1.1.1.1", VlanId = 69, PingTargets = ["10.0.0.1", "router.local"], PingAfterApply = false, SortOrder = 7,
        };

        Assert.True((await Create().SaveAsync([template])).Ok);
        NetworkTemplate loaded = Assert.Single((await Create().LoadAsync()).Value!);

        Assert.Equal(template.PingTargets, loaded.PingTargets);
        Assert.Equal(template, loaded with { PingTargets = template.PingTargets }); // records compare lists by reference
        Assert.Contains("Kantor & <Lab> é", File.ReadAllText(_file));
    }

    [Fact]
    public async Task EmptyList_StaysEmpty()
    {
        await Create().SaveAsync([]);

        Assert.Empty((await Create().LoadAsync()).Value!);
    }

    [Fact]
    public async Task CorruptFile_RestoresBackup_AndKeepsCorruptCopy()
    {
        await Create().SaveAsync([Sample("old")]);
        await Create().SaveAsync([Sample("new")]); // backup = "old"
        File.WriteAllText(_file, "{ broken");

        Result<IReadOnlyList<NetworkTemplate>> result = await Create().LoadAsync();

        Assert.Equal("old", Assert.Single(result.Value!).Name);
        Assert.Equal("{ broken", File.ReadAllText(Assert.Single(Directory.GetFiles(_directory, "templates.corrupt-*.json"))));
        Assert.Contains("old", File.ReadAllText(_file));
        Assert.Contains("old", File.ReadAllText(_backup));
    }

    [Theory]
    [InlineData("{ broken", "TPL-001")]
    [InlineData("", "TPL-001")]
    [InlineData("null", "TPL-001")]
    [InlineData("{\"schemaVersion\":1}", "TPL-001")]
    [InlineData("{\"schemaVersion\":99,\"templates\":[]}", "TPL-003")]
    public async Task UnreadableWithoutBackup_FailsAndLeavesFileAlone(string content, string code)
    {
        File.WriteAllText(_file, content);

        Result<IReadOnlyList<NetworkTemplate>> result = await Create().LoadAsync();

        Assert.Equal(code, result.Error?.Code);
        Assert.Equal(content, File.ReadAllText(_file));
    }

    [Fact]
    public async Task MissingFile_WithBackup_IsRestored()
    {
        await Create().SaveAsync([Sample("old")]);
        File.Move(_file, _backup);

        Assert.Equal("old", Assert.Single((await Create().LoadAsync()).Value!).Name);
    }

    [Fact]
    public async Task LockedFile_IsReportedAndNotReplaced()
    {
        await Create().SaveAsync([Sample("old")]);
        await Create().SaveAsync([Sample("new")]);
        using (new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal("TPL-004", (await Create().LoadAsync()).Error?.Code);
            Assert.Equal("TPL-002", (await Create().SaveAsync([Sample("x")])).Error?.Code);
        }

        Assert.Equal("new", Assert.Single((await Create().LoadAsync()).Value!).Name);
    }

    [Fact]
    public async Task HandEditedFile_IsRepaired()
    {
        File.WriteAllText(_file, """
            { // comment
              "templates": [
                null,
                { "id": "11111111-1111-1111-1111-111111111111", "name": "b", "pingTargets": null, "sortOrder": 2 },
                { "id": "11111111-1111-1111-1111-111111111111", "name": null, "sortOrder": 1 },
              ]
            }
            """);

        IReadOnlyList<NetworkTemplate> list = (await Create().LoadAsync()).Value!;

        Assert.Equal(["", "b"], list.Select(t => t.Name));
        Assert.Equal(2, list.Select(t => t.Id).Distinct().Count());
        Assert.All(list, t => Assert.NotNull(t.PingTargets));
    }

    [Fact]
    public async Task ExportThenImport_DoesNotTouchMainFile()
    {
        string export = Path.Combine(_directory, "share.json");

        await Create().ExportAsync(export, [Sample("shared")]);

        Assert.Equal("shared", Assert.Single((await Create().ImportAsync(export)).Value!).Name);
        Assert.False(File.Exists(_file));
    }

    [Theory]
    [InlineData("10.0.0.2", HealthStatus.Ok)]
    [InlineData("10.0.0.999", HealthStatus.Warning)]
    public async Task HealthCheck_ReportsInvalidTemplates(string ip, HealthStatus expected)
    {
        await Create().SaveAsync([Sample("x") with { IpAddress = ip }]);

        Assert.Equal(expected, (await new TemplatesHealthCheck(Create(), new TemplateValidator()).CheckAsync()).Status);
    }
}
