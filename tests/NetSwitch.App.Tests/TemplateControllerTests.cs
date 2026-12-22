using NetSwitch.App.Controllers;
using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Validation;

namespace NetSwitch.App.Tests;

public class TemplateControllerTests
{
    private static readonly NetworkTemplate Office = new() { Name = "Kantor", Group = "Kantor", IpAddress = "192.168.1.2", SortOrder = 1 };
    private static readonly NetworkTemplate Ruijie = new() { Name = "Ruijie", Group = "Lab", IpAddress = "10.44.77.201", VlanId = 1069, SortOrder = 5 };

    private readonly FakeRepository _repository = new(Office, Ruijie);

    private async Task<TemplateController> LoadedAsync()
    {
        var controller = new TemplateController(_repository, new TemplateValidator(), NullAppLogger.Instance);
        await controller.LoadAsync();
        return controller;
    }

    private static TemplateInput Input(string name = "Baru", bool dhcp = false, string ip = "10.0.0.2", string dns1 = "", string dns2 = "", string ping = "") =>
        new(name, " Lab ", "", dhcp, ip, 24, "", dns1, dns2, 0, true, ping);

    [Fact]
    public async Task Save_AddsNew_AndReplacesExisting()
    {
        TemplateController controller = await LoadedAsync();

        Assert.Null(await controller.SaveAsync(controller.CreateNew() with { Name = "Baru", IpAddress = "10.0.0.2" }));
        Assert.Null(await controller.SaveAsync(Office with { Name = "Kantor 2" }));

        Assert.Equal(["Kantor 2", "Ruijie", "Baru"], _repository.Stored.Select(t => t.Name));
        Assert.Equal(6, _repository.Stored[2].SortOrder);
    }

    [Fact]
    public async Task Save_InvalidOrDuplicateName_IsRejected()
    {
        TemplateController controller = await LoadedAsync();

        Assert.Equal("VAL-002", (await controller.SaveAsync(controller.CreateNew() with { Name = "kantor", IpAddress = "10.0.0.2" }))?.Code);
        Assert.Equal(0, _repository.Saves);
    }

    [Fact]
    public async Task SaveFails_ListIsUnchanged()
    {
        TemplateController controller = await LoadedAsync();
        _repository.SaveError = "TPL-002";

        Assert.Equal("TPL-002", (await controller.DeleteAsync(Office))?.Code);
        Assert.Equal(2, controller.Filter("", null).Count);
    }

    [Fact]
    public async Task LoadFailed_NothingCanBeSaved()
    {
        _repository.LoadError = "TPL-001";
        TemplateController controller = await LoadedAsync();

        Assert.NotNull(await controller.SaveAsync(Office));
        Assert.Equal(0, _repository.Saves);
    }

    [Fact]
    public async Task Duplicate_GetsFreeNameAndNewId()
    {
        TemplateController controller = await LoadedAsync();
        NetworkTemplate first = controller.CreateDuplicate(Office);
        await controller.SaveAsync(first);

        Assert.Equal("Kantor (salinan)", first.Name);
        Assert.NotEqual(Office.Id, first.Id);
        Assert.Equal("Kantor (salinan 2)", controller.CreateDuplicate(Office).Name);
    }

    [Theory]
    [InlineData("", null, 2)]
    [InlineData("1069", null, 1)]
    [InlineData("10.44", null, 1)]
    [InlineData("KANTOR", null, 1)]
    [InlineData("", "Lab", 1)]
    [InlineData("kantor", "Lab", 0)]
    public async Task Filter(string search, string? group, int expected) =>
        Assert.Equal(expected, (await LoadedAsync()).Filter(search, group).Count);

    [Fact]
    public async Task Editor_ConvertsInput()
    {
        var editor = new TemplateEditorController(await LoadedAsync(), Ruijie, isNew: false);

        NetworkTemplate t = editor.ToTemplate(Input(dns1: " 8.8.8.8 ", ping: "10.0.0.1, router.local;10.0.0.3"));

        Assert.Equal((Ruijie.Id, Ruijie.SortOrder, "Lab", "8.8.8.8", false), (t.Id, t.SortOrder, t.Group, t.Dns1, t.DnsAuto));
        Assert.Equal(["10.0.0.1", "router.local", "10.0.0.3"], t.PingTargets);
        Assert.Null(t.Gateway);
        Assert.True(editor.ToTemplate(Input()).DnsAuto);
        Assert.Null(editor.ToTemplate(Input(dhcp: true)).IpAddress);
    }

    [Fact]
    public async Task Editor_ReportsErrorPerField()
    {
        TemplateController controller = await LoadedAsync();
        var editor = new TemplateEditorController(controller, controller.CreateNew(), isNew: true);

        Assert.Equal(["Dns2", "IpAddress", "Name"], editor.Validate(Input(name: "", ip: "x", dns2: "1.1.1.1")).Keys.Order());
        Assert.Empty(editor.Validate(Input()));
    }

    private sealed class FakeRepository(params NetworkTemplate[] templates) : ITemplateRepository
    {
        public IReadOnlyList<NetworkTemplate> Stored { get; private set; } = templates;
        public int Saves { get; private set; }
        public string? LoadError { get; set; }
        public string? SaveError { get; set; }

        public Task<Result<IReadOnlyList<NetworkTemplate>>> LoadAsync(CancellationToken ct = default) =>
            Task.FromResult(LoadError is null
                ? Result<IReadOnlyList<NetworkTemplate>>.Success(Stored)
                : Result<IReadOnlyList<NetworkTemplate>>.Failure(LoadError, "x"));

        public Task<Result<bool>> SaveAsync(IEnumerable<NetworkTemplate> updated, CancellationToken ct = default)
        {
            if (SaveError is not null)
            {
                return Task.FromResult(Result<bool>.Failure(SaveError, "x"));
            }

            Saves++;
            Stored = updated.ToList();
            return Task.FromResult(Result<bool>.Success(true));
        }

        public Task<Result<bool>> ExportAsync(string path, IEnumerable<NetworkTemplate> t, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<NetworkTemplate>>> ImportAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
