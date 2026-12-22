using NetSwitch.App.Controllers;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Tests;

public class ApplyControllerTests
{
    private static readonly AdapterInfo Final = new() { Alias = "Ethernet", IpAddress = "10.0.0.2", PrefixLength = 24, VlanId = 69 };

    private static Result<ApplyReport> Ok(AdapterInfo final, params PingResult[] pings) =>
        Result<ApplyReport>.Success(new ApplyReport { ChangesStarted = true, Final = final, Pings = pings });

    private static Result<ApplyReport> Failed(bool changesStarted) =>
        new(false, new ApplyReport { ChangesStarted = changesStarted }, new AppError("NET-001", "x"));

    private static (ApplyController Controller, FakeOrchestrator Fake) Create(Result<ApplyReport> answer)
    {
        var fake = new FakeOrchestrator(answer);
        return (new ApplyController(fake, fake), fake);
    }

    private static readonly Progress<ApplyStep> NoProgress = new();

    [Fact]
    public async Task Success_AndPingWithoutReply()
    {
        var reply = new PingResult { Host = "10.0.0.1", Status = PingStatus.Success, RoundtripMs = 1 };

        Assert.Equal(ApplyOutcomeKind.Success,
            (await Create(Ok(Final, reply)).Controller.ApplyAsync(new NetworkTemplate { Name = "A" }, "Ethernet", NoProgress)).Kind);

        ApplyOutcome silent = await Create(Ok(Final, reply with { Status = PingStatus.TimedOut })).Controller
            .ApplyAsync(new NetworkTemplate { Name = "A" }, "Ethernet", NoProgress);
        Assert.Equal(ApplyOutcomeKind.Warning, silent.Kind);
        Assert.False(silent.OfferRollback);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failure_OffersRollbackOnlyAfterChanges(bool changesStarted)
    {
        ApplyController controller = Create(Failed(changesStarted)).Controller;

        Assert.Equal(changesStarted, (await controller.ApplyAsync(new NetworkTemplate(), "Ethernet", NoProgress)).OfferRollback);
        Assert.False((await controller.RollbackAsync("Ethernet", NoProgress)).OfferRollback);
    }

    [Fact]
    public async Task ReturnToDhcp_UsesVlanZero_AndWarnsWithoutLease()
    {
        (ApplyController controller, FakeOrchestrator fake) = Create(Ok(Final with { IsDhcp = true, IpAddress = "169.254.1.1" }));

        Assert.Equal(ApplyOutcomeKind.Warning, (await controller.ReturnToDhcpAsync("Ethernet", NoProgress)).Kind);
        Assert.True(fake.Applied is { UseDhcp: true, DnsAuto: true, VlanId: 0 });
    }

    private sealed class FakeOrchestrator(Result<ApplyReport> answer) : IApplyOrchestrator, ISnapshotService
    {
        public NetworkTemplate? Applied { get; private set; }

        public Task<Result<ApplyReport>> ApplyAsync(NetworkTemplate template, string alias, IProgress<ApplyStep>? progress = null, CancellationToken ct = default)
        {
            Applied = template;
            return Task.FromResult(answer);
        }

        public Task<Result<ApplyReport>> RollbackAsync(string alias, IProgress<ApplyStep>? progress = null, CancellationToken ct = default) => Task.FromResult(answer);
        public Task<Result<string>> SaveAsync(AdapterInfo current, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Result<AdapterInfo>> LoadLatestAsync(string alias, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
