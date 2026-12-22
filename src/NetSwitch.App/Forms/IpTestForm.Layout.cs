namespace NetSwitch.App.Forms;

/// <summary>Layout of IpTestForm, written in code. Only creates and arranges controls.</summary>
public partial class IpTestForm
{
    private readonly Label _adapterLabel = new();
    private readonly TableLayoutPanel _inputTable = new();
    private readonly TextBox _ipTextBox = new();
    private readonly NumericUpDown _prefixNumeric = new();
    private readonly Label _maskLabel = new();
    private readonly TextBox _gatewayTextBox = new();
    private readonly TextBox _dns1TextBox = new();
    private readonly TextBox _dns2TextBox = new();
    private readonly NumericUpDown _vlanNumeric = new();
    private readonly Label _vlanHintLabel = new();
    private readonly FlowLayoutPanel _buttonBar = new();
    private readonly Button _vlanButton = new();
    private readonly Button _staticButton = new();
    private readonly Button _dnsButton = new();
    private readonly Button _dhcpButton = new();
    private readonly Label _resultLabel = new();

    private void BuildLayout()
    {
        SuspendLayout();

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Uji IP/VLAN — NetSwitch";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        MinimumSize = new Size(520, 400);
        ClientSize = new Size(540, 380);

        _adapterLabel.AutoSize = true;
        _adapterLabel.Font = new Font(Font, FontStyle.Bold);
        _adapterLabel.Margin = new Padding(3, 3, 3, 10);

        // ---------- input: caption | field | hint ----------
        _inputTable.AutoSize = true;
        _inputTable.ColumnCount = 3;
        _prefixNumeric.Minimum = 1;
        _prefixNumeric.Maximum = 32;
        _vlanNumeric.Maximum = 4094;
        _vlanNumeric.Enabled = false;
        _vlanHintLabel.Text = "membaca…";
        AddRow("VLAN ID:", _vlanNumeric, _vlanHintLabel);
        AddRow("IP address:", _ipTextBox, new Label());
        AddRow("Prefix:", _prefixNumeric, _maskLabel);
        AddRow("Gateway:", _gatewayTextBox, new Label { Text = "kosong = tanpa gateway" });
        AddRow("DNS 1:", _dns1TextBox, new Label { Text = "kosong = otomatis" });
        AddRow("DNS 2:", _dns2TextBox, new Label());

        // ---------- buttons ----------
        _vlanButton.Text = "Set VLAN";
        _vlanButton.Enabled = false;
        _staticButton.Text = "Set IP static";
        _dnsButton.Text = "Set DNS";
        _dhcpButton.Text = "Kembali ke DHCP";
        _buttonBar.AutoSize = true;
        _buttonBar.Margin = new Padding(0, 10, 0, 6);
        foreach (Button button in new[] { _vlanButton, _staticButton, _dnsButton, _dhcpButton })
        {
            button.AutoSize = true;
            _buttonBar.Controls.Add(button);
        }

        // Fills the rest of the window; long messages wrap.
        _resultLabel.Dock = DockStyle.Fill;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.Controls.Add(_adapterLabel, 0, 0);
        root.Controls.Add(_inputTable, 0, 1);
        root.Controls.Add(_buttonBar, 0, 2);
        root.Controls.Add(_resultLabel, 0, 3);
        Controls.Add(root);

        ResumeLayout(performLayout: true);
    }

    private void AddRow(string caption, Control field, Label hint)
    {
        int row = _inputTable.RowCount++;
        field.Width = 160;
        hint.AutoSize = true;
        hint.Anchor = AnchorStyles.Left;
        hint.ForeColor = SystemColors.GrayText;
        _inputTable.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        _inputTable.Controls.Add(field, 1, row);
        _inputTable.Controls.Add(hint, 2, row);
    }
}
