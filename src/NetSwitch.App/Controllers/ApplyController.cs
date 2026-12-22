using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Controllers;

public enum ApplyOutcomeKind
{
    Success,
    Warning, // applied, but no ping reply or no DHCP address yet
    Failed,
}

/// <summary>What MainForm shows after apply / DHCP / rollback.</summary>
public sealed record ApplyOutcome(ApplyOutcomeKind Kind, string Title, string Message, bool OfferRollback);

/// <summary>Logic behind the APPLY / Kembali ke DHCP / Rollback buttons.</summary>
public sealed class ApplyController
{
    private readonly IApplyOrchestrator _orchestrator;
    private readonly ISnapshotService _snapshots;

    public ApplyController(IApplyOrchestrator orchestrator, ISnapshotService snapshots)
    {
        _orchestrator = orchestrator;
        _snapshots = snapshots;
    }

    public async Task<ApplyOutcome> ApplyAsync(NetworkTemplate template, string alias, IProgress<ApplyStep> progress) =>
        ToOutcome(template.Name, await _orchestrator.ApplyAsync(template, alias, progress), canRollback: true);

    /// <summary>DHCP + automatic DNS + VLAN 0, through the normal flow, so it can be rolled back too.</summary>
    public async Task<ApplyOutcome> ReturnToDhcpAsync(string alias, IProgress<ApplyStep> progress) =>
        await ApplyAsync(new NetworkTemplate { Name = "DHCP", UseDhcp = true, DnsAuto = true, VlanId = 0 }, alias, progress);

    public async Task<ApplyOutcome> RollbackAsync(string alias, IProgress<ApplyStep> progress) =>
        // No rollback offer when the rollback itself failed; the user can press the button again.
        ToOutcome("Rollback", await _orchestrator.RollbackAsync(alias, progress), canRollback: false);

    /// <summary>The configuration a rollback would restore, for the confirmation question.</summary>
    public async Task<Result<string>> DescribeRollbackAsync(string alias)
    {
        Result<AdapterInfo> snapshot = await _snapshots.LoadLatestAsync(alias);
        return snapshot.Ok
            ? Result<string>.Success($"{MainController.FormatConfig(snapshot.Value!)}  ·  VLAN {snapshot.Value!.VlanId ?? 0}")
            : Result<string>.Failure(snapshot.Error!);
    }

    private static ApplyOutcome ToOutcome(string title, Result<ApplyReport> result, bool canRollback)
    {
        if (!result.Ok)
        {
            return new ApplyOutcome(ApplyOutcomeKind.Failed, $"{title} ✗", $"'{title}' gagal. {result.Error}",
                OfferRollback: canRollback && result.Value?.ChangesStarted == true);
        }

        ApplyReport report = result.Value!;
        AdapterInfo final = report.Final!;
        var notes = new List<string>();
        bool noLease = final.IsDhcp && (final.IpAddress is null || final.IpAddress.StartsWith("169.254.", StringComparison.Ordinal));
        if (noLease)
        {
            notes.Add("Belum mendapat IP dari server DHCP — cek kabel/VLAN, lalu klik Refresh.");
        }
        else
        {
            notes.Add($"{final.IpAddress}/{final.PrefixLength}, VLAN {final.VlanId ?? 0}.");
        }

        notes.AddRange(report.Pings.Select(p => p.Status == PingStatus.Success
            ? $"Ping {p.Host}: {p.RoundtripMs} ms."
            : $"Ping {p.Host}: tidak ada balasan."));

        bool warning = noLease || report.Pings.Any(p => p.Status != PingStatus.Success);
        return new ApplyOutcome(warning ? ApplyOutcomeKind.Warning : ApplyOutcomeKind.Success, $"{title} ✓",
            $"'{title}' terpasang. {string.Join(" ", notes)}", OfferRollback: false);
    }
}
