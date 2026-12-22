namespace NetSwitch.App.Forms;

/// <summary>Layout of TemplateEditorForm, written in code. Only creates and arranges controls.</summary>
public partial class TemplateEditorForm
{
    private readonly TableLayoutPanel _inputTable = new();
    private readonly TextBox _nameTextBox = new();
    private readonly ComboBox _groupComboBox = new();
    private readonly TextBox _descriptionTextBox = new();
    private readonly NumericUpDown _vlanNumeric = new();
    private readonly CheckBox _dhcpCheckBox = new();
    private readonly TextBox _ipTextBox = new();
    private readonly NumericUpDown _prefixNumeric = new();
    private readonly Label _maskLabel = new();
    private readonly TextBox _gatewayTextBox = new();
    private readonly TextBox _dns1TextBox = new();
    private readonly TextBox _dns2TextBox = new();
    private readonly CheckBox _pingCheckBox = new();
    private readonly TextBox _pingTargetsTextBox = new();
    private readonly Label _messageLabel = new();
    private readonly Button _saveButton = new();
    private readonly Button _cancelButton = new();
    private readonly ErrorProvider _errorProvider = new();

    private void BuildLayout()
    {
        SuspendLayout();

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(600, 540);
        MinimumSize = new Size(600, 560);

        _errorProvider.ContainerControl = this;
        _errorProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        // ---------- input: caption | field | hint ----------
        _vlanNumeric.Maximum = 4094;
        _prefixNumeric.Minimum = 1;
        _prefixNumeric.Maximum = 32;
        _dhcpCheckBox.Text = "DHCP (IP otomatis)";
        _pingCheckBox.Text = "Ping setelah apply";

        _inputTable.AutoSize = true;
        _inputTable.ColumnCount = 3;
        AddRow("Nama:", _nameTextBox, 260);
        AddRow("Grup:", _groupComboBox, 260, "boleh kosong");
        AddRow("Keterangan:", _descriptionTextBox, 260, "boleh kosong");
        AddRow("VLAN ID:", _vlanNumeric, 160, "0 = tanpa tag");
        AddRow("", _dhcpCheckBox, 260);
        AddRow("IP address:", _ipTextBox, 160);
        AddRow("Prefix:", _prefixNumeric, 160, _maskLabel);
        AddRow("Gateway:", _gatewayTextBox, 160, "kosong = tanpa gateway");
        AddRow("DNS 1:", _dns1TextBox, 160, "kosong = otomatis");
        AddRow("DNS 2:", _dns2TextBox, 160);
        AddRow("", _pingCheckBox, 260);
        AddRow("Ping target:", _pingTargetsTextBox, 260, "pisahkan dengan koma;\nkosong = gateway");

        // ---------- message + buttons ----------
        _messageLabel.Dock = DockStyle.Fill;
        _messageLabel.ForeColor = Color.Firebrick;

        _saveButton.Text = "Simpan";
        _saveButton.AutoSize = true;
        _cancelButton.Text = "Batal";
        _cancelButton.AutoSize = true;
        _cancelButton.DialogResult = DialogResult.Cancel;

        var buttonBar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttonBar.Controls.AddRange([_cancelButton, _saveButton]);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(_inputTable, 0, 0);
        root.Controls.Add(_messageLabel, 0, 1);
        root.Controls.Add(buttonBar, 0, 2);
        Controls.Add(root);

        AcceptButton = _saveButton;
        CancelButton = _cancelButton;

        ResumeLayout(performLayout: true);
    }

    private void AddRow(string caption, Control field, int width, string hint = "") =>
        AddRow(caption, field, width, new Label { Text = hint });

    private void AddRow(string caption, Control field, int width, Label hint)
    {
        int row = _inputTable.RowCount++;
        field.Width = width;
        field.Anchor = AnchorStyles.Left;
        hint.AutoSize = true;
        hint.Anchor = AnchorStyles.Left;
        hint.ForeColor = SystemColors.GrayText;
        hint.Margin = new Padding(22, 0, 3, 0); // room for the red error icon
        _inputTable.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        _inputTable.Controls.Add(field, 1, row);
        _inputTable.Controls.Add(hint, 2, row);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _errorProvider.Dispose(); // not in Controls, so the form does not dispose it for us
        }
        base.Dispose(disposing);
    }
}
