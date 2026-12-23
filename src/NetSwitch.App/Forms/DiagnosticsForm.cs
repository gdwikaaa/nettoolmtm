using System.Runtime.InteropServices;
using NetSwitch.App.Controllers;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Forms;

/// <summary>Shows the health of every module, with a report to copy when asking for help.</summary>
public partial class DiagnosticsForm : Form
{
    private readonly DiagnosticsController _controller;
    private readonly CancellationTokenSource _closing = new();

    public DiagnosticsForm(DiagnosticsController controller)
    {
        _controller = controller;
        BuildLayout();

        Shown += async (_, _) => await RunAsync();
        FormClosing += (_, _) => _closing.Cancel(); // stops PowerShell when closed halfway
        _rerunButton.Click += async (_, _) => await RunAsync();
        _copyButton.Click += (_, _) => CopyReport();
        _listView.SelectedIndexChanged += (_, _) => ShowDetail();
    }

    private async Task RunAsync()
    {
        SetBusy(true);
        DiagnosticsReport report = await _controller.RunAsync(_closing.Token);
        if (IsDisposed || _closing.IsCancellationRequested)
        {
            return;
        }

        FillList(report);
        SetBusy(false);
        _summaryLabel.Text = DiagnosticsController.FormatSummary(report);
        _summaryLabel.ForeColor = ColorFor(report.Results.Max(r => r.Status)); // enum order: Ok < Warning < Error
    }

    private void FillList(DiagnosticsReport report)
    {
        _listView.BeginUpdate();
        _listView.Items.Clear();
        foreach (HealthResult result in report.Results)
        {
            var item = new ListViewItem(DiagnosticsController.FormatStatus(result.Status))
            {
                Tag = result,
                UseItemStyleForSubItems = false, // only the status column gets a color
                ForeColor = ColorFor(result.Status),
            };
            item.SubItems.Add(DiagnosticsController.FormatModule(result));
            item.SubItems.Add(result.Message);
            _listView.Items.Add(item);
        }
        _listView.EndUpdate();
        ShowDetail();
    }

    private void ShowDetail()
    {
        _detailTextBox.Text = _listView.SelectedItems.Count == 0
            ? ""
            : _listView.SelectedItems[0].Tag is HealthResult result
                ? $"{result.Message}{Environment.NewLine}{Environment.NewLine}{result.Detail}".ReplaceLineEndings(Environment.NewLine)
                : "";
    }

    private void CopyReport()
    {
        if (_controller.LastReport is not { } report)
        {
            return;
        }

        try
        {
            Clipboard.SetText(report.Text);
            _summaryLabel.Text = "Laporan sudah dicopy. Tempel dengan Ctrl+V.";
        }
        catch (ExternalException)
        {
            // Another program is holding the clipboard.
            _summaryLabel.Text = "Clipboard sedang dipakai program lain. Coba klik lagi.";
        }
    }

    private void SetBusy(bool busy)
    {
        _rerunButton.Enabled = !busy;
        _copyButton.Enabled = !busy;
        UseWaitCursor = busy;
        if (busy)
        {
            _summaryLabel.Text = "Mengecek semua modul…";
            _summaryLabel.ForeColor = SystemColors.GrayText;
        }
    }

    private static Color ColorFor(HealthStatus status) => status switch
    {
        HealthStatus.Ok => Color.ForestGreen,
        HealthStatus.Warning => Color.DarkOrange,
        _ => Color.Firebrick,
    };
}
