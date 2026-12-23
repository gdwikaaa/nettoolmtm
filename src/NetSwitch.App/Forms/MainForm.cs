using System.Diagnostics;
using NetSwitch.App.Controllers;
using NetSwitch.Common.Logging;
using NetSwitch.Core;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Forms;

/// <summary>
/// Main window. Kept thin: event handlers call the controller and only update controls.
/// Controls and layout live in MainForm.Layout.cs.
/// </summary>
public partial class MainForm : Form
{
    private const int MaxLogChars = 200_000;

    private readonly MainController _controller;
    private readonly ApplyController _applyController;
    private readonly TemplatePanel _templatePanel;
    private readonly FileLogger _logger;
    private readonly Action<string?> _openPingWindow;
    private readonly Action<IWin32Window, AdapterInfo> _openIpTestDialog;
    private bool _isBusy;
    private bool _isApplying;
    private bool _isFillingAdapters; // true while the combo is being refilled → ignore selection events

    /// <param name="openPingWindow">Opens a Ping window for a host (given by Program.cs, which owns the services).</param>
    /// <param name="openIpTestDialog">Shows the IP test dialog; returns when it is closed.</param>
    /// <param name="openDiagnostics">Shows the diagnostics dialog.</param>
    public MainForm(MainController controller, ApplyController applyController, TemplatePanel templatePanel, FileLogger logger, bool isAdministrator, string dataDirectory,
        Action<string?> openPingWindow, Action<IWin32Window, AdapterInfo> openIpTestDialog, Action<IWin32Window> openDiagnostics)
    {
        _controller = controller;
        _applyController = applyController;
        _templatePanel = templatePanel;
        _logger = logger;
        _openPingWindow = openPingWindow;
        _openIpTestDialog = openIpTestDialog;

        BuildLayout();

        _adminStatusLabel.Text = isAdministrator ? "Administrator ✓" : "Bukan Administrator ✗ — jalankan ulang sebagai Administrator";
        _dataDirectoryLabel.Text = $"Data: {dataDirectory}";
        _showAllCheckBox.Checked = controller.ShowAllAdapters;

        // Wire events: "+=" subscribes a method to an event.
        _logger.LineWritten += AppendLogLine;
        Shown += async (_, _) => await ReloadAdaptersAsync();
        FormClosed += (_, _) => _logger.LineWritten -= AppendLogLine;
        _refreshButton.Click += async (_, _) => await ReloadAdaptersAsync();
        _showAllCheckBox.CheckedChanged += async (_, _) => await ReloadAdaptersAsync();
        _adapterComboBox.SelectedIndexChanged += async (_, _) => await OnAdapterSelectionChangedAsync();
        _pingButton.Click += (_, _) => _openPingWindow(MainController.DefaultPingHost(SelectedAdapter));
        _ipTestButton.Click += async (_, _) => await OpenIpTestAsync();
        _templatePanel.SelectedTemplateChanged += UpdateActionButtons;
        _applyButton.Click += async (_, _) => await ApplySelectedAsync();
        _dhcpButton.Click += async (_, _) => await RunApplyAsync(_applyController.ReturnToDhcpAsync);
        _rollbackButton.Click += async (_, _) => await ConfirmRollbackAsync();
        _exitMenuItem.Click += (_, _) => Close();
        _pingMenuItem.Click += (_, _) => _openPingWindow(MainController.DefaultPingHost(SelectedAdapter));
        _diagnosticsMenuItem.Click += (_, _) => openDiagnostics(this);
        _openLogsMenuItem.Click += (_, _) => Process.Start(new ProcessStartInfo(_logger.LogDirectory) { UseShellExecute = true });
        FormClosing += OnFormClosing;
        UpdateActionButtons();
    }

    private AdapterInfo? SelectedAdapter => (_adapterComboBox.SelectedItem as AdapterListItem)?.Adapter;

    // ---------- apply ----------

    private async Task ApplySelectedAsync()
    {
        if (_templatePanel.SelectedTemplate is { } template)
        {
            await RunApplyAsync((alias, progress) => _applyController.ApplyAsync(template, alias, progress));
        }
    }

    private async Task ConfirmRollbackAsync()
    {
        if (SelectedAdapter is not { } adapter)
        {
            return;
        }

        Result<string> target = await _applyController.DescribeRollbackAsync(adapter.Alias);
        if (!target.Ok)
        {
            MessageBox.Show(this, target.Error!.ToString(), "Rollback", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else if (MessageBox.Show(this, $"Kembalikan '{adapter.Alias}' ke kondisi sebelum apply terakhir?\n\n{target.Value}",
            "Rollback", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
        {
            await RunApplyAsync(_applyController.RollbackAsync);
        }
    }

    /// <summary>Runs apply/DHCP/rollback on the selected adapter: live progress, result, and a rollback offer on failure.</summary>
    private async Task RunApplyAsync(Func<string, IProgress<ApplyStep>, Task<ApplyOutcome>> action)
    {
        if (SelectedAdapter is not { } adapter || _isBusy)
        {
            return;
        }

        // Progress<T> remembers the UI thread, so the callback may touch controls.
        var progress = new Progress<ApplyStep>(step => ShowApplyMessage(step.ToString(), SystemColors.ControlText));
        ApplyOutcome outcome;
        _isApplying = true;
        SetBusy(true);
        try
        {
            outcome = await action(adapter.Alias, progress);
        }
        finally
        {
            _isApplying = false;
            SetBusy(false);
        }

        ShowApplyMessage(outcome.Message, outcome.Kind switch
        {
            ApplyOutcomeKind.Success => Color.ForestGreen,
            ApplyOutcomeKind.Warning => Color.DarkOrange,
            _ => Color.Firebrick,
        });
        _lastApplyLabel.Text = $"Terakhir: {outcome.Title} {DateTime.Now:HH:mm}";
        await ReloadAdaptersAsync();

        if (outcome.OfferRollback && MessageBox.Show(this,
            $"{outcome.Message}\n\nSebagian pengaturan mungkin sudah berubah. Kembalikan ke kondisi sebelumnya sekarang?",
            "Apply gagal", MessageBoxButtons.YesNo, MessageBoxIcon.Error) == DialogResult.Yes)
        {
            await RunApplyAsync(_applyController.RollbackAsync);
        }
    }

    private void ShowApplyMessage(string text, Color color)
    {
        _applyMessageLabel.Text = text;
        _applyMessageLabel.ForeColor = color;
    }

    private void UpdateActionButtons()
    {
        bool ready = !_isBusy && SelectedAdapter is not null;
        _applyButton.Enabled = ready && _templatePanel.SelectedTemplate is not null;
        _dhcpButton.Enabled = ready;
        _rollbackButton.Enabled = ready;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_isApplying && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true; // closing halfway could leave the adapter without an IP
            MessageBox.Show(this, "Tunggu sampai proses apply selesai.", "NetSwitch", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ---------- adapters ----------

    private async Task OpenIpTestAsync()
    {
        if (SelectedAdapter is { } adapter)
        {
            _openIpTestDialog(this, adapter);
            await ReloadAdaptersAsync(); // show the new configuration
        }
    }

    private async Task ReloadAdaptersAsync()
    {
        SetBusy(true);
        try
        {
            // `await`: the UI thread is free while PowerShell runs → window does not freeze.
            AdapterListState state = await _controller.LoadAdaptersAsync(_showAllCheckBox.Checked);
            FillAdapterList(state);
            await ShowVlanAsync();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void FillAdapterList(AdapterListState state)
    {
        _isFillingAdapters = true;
        _adapterComboBox.BeginUpdate();
        _adapterComboBox.Items.Clear();
        foreach (AdapterInfo adapter in state.Adapters)
        {
            _adapterComboBox.Items.Add(new AdapterListItem(adapter));
        }
        _adapterComboBox.EndUpdate();

        int selectedIndex = state.Selected is null ? -1 : state.Adapters.ToList().IndexOf(state.Selected);
        _adapterComboBox.SelectedIndex = selectedIndex;
        _isFillingAdapters = false;

        if (state.ErrorMessage is not null)
        {
            ShowError(state.ErrorMessage);
        }
        else if (state.Selected is not null)
        {
            ShowAdapter(state.Selected);
        }
    }

    private async Task OnAdapterSelectionChangedAsync()
    {
        if (_isFillingAdapters || _adapterComboBox.SelectedItem is not AdapterListItem item)
        {
            return;
        }

        _controller.OnAdapterSelected(item.Adapter);
        ShowAdapter(item.Adapter);
        await ShowVlanAsync();
    }

    private async Task ShowVlanAsync()
    {
        if (SelectedAdapter is not { } adapter)
        {
            return;
        }

        string vlanText = await _controller.GetVlanTextAsync(adapter);
        if (ReferenceEquals(adapter, SelectedAdapter)) // the user may have picked another adapter meanwhile
        {
            _detailsLabel.Text = MainController.FormatDetails(adapter, vlanText);
        }
    }

    private void ShowAdapter(AdapterInfo adapter)
    {
        _statusLabel.Text = MainController.FormatStatus(adapter.Status);
        _statusLabel.ForeColor = adapter.Status == AdapterStatus.Up ? Color.ForestGreen : Color.Firebrick;
        _configLabel.Text = "Saat ini:  " + MainController.FormatConfig(adapter);
        _detailsLabel.Text = MainController.FormatDetails(adapter, "VLAN …");
    }

    private void ShowError(string message)
    {
        _statusLabel.Text = "● Error";
        _statusLabel.ForeColor = Color.Firebrick;
        _configLabel.Text = message;
        _detailsLabel.Text = "Lihat panel log di bawah untuk detail.";
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        _adapterComboBox.Enabled = !busy;
        _refreshButton.Enabled = !busy;
        _showAllCheckBox.Enabled = !busy;
        _ipTestButton.Enabled = !busy;
        _templatePanel.Enabled = !_isApplying;
        _menuStrip.Enabled = !_isApplying;
        UpdateActionButtons();
        UseWaitCursor = busy;
        if (busy && !_isApplying)
        {
            _statusLabel.Text = "Memuat adapter…";
            _statusLabel.ForeColor = SystemColors.GrayText;
        }
    }

    /// <summary>
    /// Called for every log line. May come from a background thread, and WinForms controls
    /// may only be touched on the UI thread → BeginInvoke hands the work over to the UI thread.
    /// </summary>
    private void AppendLogLine(string line)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(() => AppendLogLine(line)));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
            {
                // Window is closing — ignore.
            }
            return;
        }

        if (_logTextBox.TextLength > MaxLogChars)
        {
            _logTextBox.Clear();
        }
        // TextBox only breaks lines on "\r\n"; multi-line PowerShell scripts in the log use "\n".
        _logTextBox.AppendText(line.ReplaceLineEndings(Environment.NewLine) + Environment.NewLine);
    }

    /// <summary>Combo box item: holds the adapter, shows a friendly text.</summary>
    private sealed record AdapterListItem(AdapterInfo Adapter)
    {
        public override string ToString() => MainController.FormatListItem(Adapter);
    }
}
