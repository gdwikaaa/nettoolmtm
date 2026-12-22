using NetSwitch.App.Controllers;
using NetSwitch.Common.Logging;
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
    private readonly TemplatePanel _templatePanel;
    private readonly FileLogger _logger;
    private readonly Action<string?> _openPingWindow;
    private readonly Action<IWin32Window, AdapterInfo> _openIpTestDialog;
    private bool _isFillingAdapters; // true while the combo is being refilled → ignore selection events

    /// <param name="openPingWindow">Opens a Ping window for a host (given by Program.cs, which owns the services).</param>
    /// <param name="openIpTestDialog">Shows the IP test dialog; returns when it is closed.</param>
    public MainForm(MainController controller, TemplatePanel templatePanel, FileLogger logger, bool isAdministrator, string dataDirectory,
        Action<string?> openPingWindow, Action<IWin32Window, AdapterInfo> openIpTestDialog)
    {
        _controller = controller;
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
    }

    private AdapterInfo? SelectedAdapter => (_adapterComboBox.SelectedItem as AdapterListItem)?.Adapter;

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
        _adapterComboBox.Enabled = !busy;
        _refreshButton.Enabled = !busy;
        _showAllCheckBox.Enabled = !busy;
        _ipTestButton.Enabled = !busy;
        UseWaitCursor = busy;
        if (busy)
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
