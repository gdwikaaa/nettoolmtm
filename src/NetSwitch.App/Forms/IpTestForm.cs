using NetSwitch.App.Controllers;
using NetSwitch.Common.Net;
using NetSwitch.Core;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Forms;

/// <summary>
/// Test window for the IP and VLAN modules (M4/M5): change one adapter by hand.
/// Opened as a dialog, so the main window cannot start something else meanwhile.
/// </summary>
public partial class IpTestForm : Form
{
    private readonly IpTestController _controller;
    private bool _isBusy;

    public IpTestForm(IpTestController controller)
    {
        _controller = controller;
        BuildLayout();
        FillFrom(controller.Adapter);

        _prefixNumeric.ValueChanged += (_, _) => ShowMask();
        _staticButton.Click += async (_, _) => await RunAsync("Set IP static", () => _controller.SetStaticAsync(ReadInput()));
        _dnsButton.Click += async (_, _) => await RunAsync("Set DNS", () => _controller.SetDnsAsync(ReadInput()));
        _dhcpButton.Click += async (_, _) => await RunAsync("Kembali ke DHCP dan VLAN 0 (adapter bisa restart)", _controller.SetDhcpAsync);
        _vlanButton.Click += async (_, _) => await RunAsync("Set VLAN (adapter restart)", () => _controller.SetVlanAsync((int)_vlanNumeric.Value));
        Shown += async (_, _) => await LoadVlanAsync();
        FormClosing += (_, e) => e.Cancel = _isBusy; // do not close halfway through a change
    }

    private void FillFrom(AdapterInfo adapter)
    {
        _adapterLabel.Text = MainController.FormatListItem(adapter);
        _ipTextBox.Text = adapter.IpAddress;
        _prefixNumeric.Value = adapter.PrefixLength is >= 1 and <= 32 ? adapter.PrefixLength : 24;
        _gatewayTextBox.Text = adapter.Gateway;
        if (!adapter.IsDnsAutomatic)
        {
            _dns1TextBox.Text = adapter.DnsServers.ElementAtOrDefault(0);
            _dns2TextBox.Text = adapter.DnsServers.ElementAtOrDefault(1);
        }
        ShowMask();
    }

    /// <summary>The VLAN button stays disabled until the driver is known to support it.</summary>
    private async Task LoadVlanAsync()
    {
        Result<VlanCapability> result = await _controller.GetVlanAsync();
        if (IsDisposed)
        {
            return; // closed while reading
        }

        _vlanHintLabel.Text = MainController.FormatVlan(result);
        if (result.Ok && result.Value!.IsSupported)
        {
            _vlanNumeric.Value = Math.Clamp(result.Value.CurrentValue ?? 0, 0, (int)_vlanNumeric.Maximum);
            _vlanNumeric.Enabled = true;
            _vlanButton.Enabled = true;
        }
    }

    private NetworkTemplate ReadInput() => new()
    {
        IpAddress = _ipTextBox.Text.Trim(),
        PrefixLength = (int)_prefixNumeric.Value,
        Gateway = _gatewayTextBox.Text.Trim(),
        Dns1 = _dns1TextBox.Text.Trim(),
        Dns2 = _dns2TextBox.Text.Trim(),
    };

    private void ShowMask() => _maskLabel.Text = "= " + IpHelper.PrefixToMask((int)_prefixNumeric.Value);

    private async Task RunAsync(string actionName, Func<Task<IpTestOutcome>> action)
    {
        DialogResult answer = MessageBox.Show(this,
            $"{actionName} pada adapter '{_controller.Adapter.Alias}'?\n\nKoneksi bisa terputus. Jendela uji ini tidak membuat snapshot, jadi tidak bisa di-rollback.",
            "Konfirmasi", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.OK)
        {
            return;
        }

        SetBusy(true);
        ShowMessage($"{actionName}…", SystemColors.GrayText);
        try
        {
            IpTestOutcome outcome = await action();
            ShowMessage(outcome.Message, outcome.Ok ? Color.ForestGreen : Color.Firebrick);
            await LoadVlanAsync();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ShowMessage(string text, Color color)
    {
        _resultLabel.Text = text;
        _resultLabel.ForeColor = color;
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        _inputTable.Enabled = !busy;
        _buttonBar.Enabled = !busy;
        UseWaitCursor = busy;
    }
}
