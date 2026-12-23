namespace NetSwitch.App.Forms;

/// <summary>
/// Layout of MainForm, written in code (no Visual Studio designer).
/// Only creates and arranges controls — no logic here.
/// </summary>
public partial class MainForm
{
    // Menu
    private readonly MenuStrip _menuStrip = new();
    private readonly ToolStripMenuItem _exitMenuItem = new("Keluar");
    private readonly ToolStripMenuItem _pingMenuItem = new("Ping…");
    private readonly ToolStripMenuItem _diagnosticsMenuItem = new("Diagnostik…");
    private readonly ToolStripMenuItem _openLogsMenuItem = new("Buka folder log");

    // Adapter bar
    private readonly ComboBox _adapterComboBox = new();
    private readonly Button _refreshButton = new();
    private readonly CheckBox _showAllCheckBox = new();
    private readonly Button _pingButton = new();
    private readonly Button _ipTestButton = new();
    private readonly Label _statusLabel = new();

    // Current configuration
    private readonly Label _configLabel = new();
    private readonly Label _detailsLabel = new();

    // Action bar
    private readonly Button _applyButton = new();
    private readonly Button _dhcpButton = new();
    private readonly Button _rollbackButton = new();
    private readonly Label _applyMessageLabel = new();

    // Log panel
    private readonly TextBox _logTextBox = new();

    // Status strip (bottom)
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _adminStatusLabel = new();
    private readonly ToolStripStatusLabel _lastApplyLabel = new();
    private readonly ToolStripStatusLabel _dataDirectoryLabel = new();

    private void BuildLayout()
    {
        SuspendLayout();

        // Sizes below are written for 96 DPI (100 %); Windows scales them on 125 %/150 % screens.
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "NetSwitch";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(860, 660);
        ClientSize = new Size(1080, 800);

        // ---------- menu ("&" = shortcut letter with Alt) ----------
        _menuStrip.Items.AddRange(
        [
            new ToolStripMenuItem("&File", null, _exitMenuItem),
            new ToolStripMenuItem("&Tools", null, _pingMenuItem),
            new ToolStripMenuItem("&Bantuan", null, _diagnosticsMenuItem, _openLogsMenuItem),
        ]);
        MainMenuStrip = _menuStrip;

        // ---------- adapter bar ----------
        var adapterCaption = new Label { Text = "Adapter:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };

        _adapterComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _adapterComboBox.Width = 420;
        _adapterComboBox.Anchor = AnchorStyles.Left;

        _refreshButton.Text = "⟳ Refresh";
        _refreshButton.AutoSize = true;
        _refreshButton.Anchor = AnchorStyles.Left;

        _showAllCheckBox.Text = "Tampilkan semua (Wi-Fi/virtual)";
        _showAllCheckBox.AutoSize = true;
        _showAllCheckBox.Anchor = AnchorStyles.Left;
        _showAllCheckBox.Margin = new Padding(12, 3, 3, 3);

        _pingButton.Text = "Ping…";
        _pingButton.AutoSize = true;
        _pingButton.Anchor = AnchorStyles.Left;

        _ipTestButton.Text = "Uji IP/VLAN…";
        _ipTestButton.AutoSize = true;
        _ipTestButton.Anchor = AnchorStyles.Left;

        _statusLabel.AutoSize = true;
        _statusLabel.Anchor = AnchorStyles.Left;
        _statusLabel.Margin = new Padding(12, 0, 0, 0);
        _statusLabel.Font = new Font(Font, FontStyle.Bold);

        var adapterBar = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 6),
        };
        adapterBar.Controls.AddRange([adapterCaption, _adapterComboBox, _refreshButton, _showAllCheckBox, _pingButton, _ipTestButton, _statusLabel]);

        // ---------- current configuration ----------
        _configLabel.AutoSize = true;
        _configLabel.Font = new Font(Font.FontFamily, 10.5f, FontStyle.Regular);
        _configLabel.Margin = new Padding(3, 3, 3, 0);

        _detailsLabel.AutoSize = true;
        _detailsLabel.ForeColor = SystemColors.GrayText;
        _detailsLabel.Margin = new Padding(3, 2, 3, 8);

        // ---------- action bar ----------
        _applyButton.Text = "▶ APPLY";
        _applyButton.Font = new Font(Font, FontStyle.Bold);
        _dhcpButton.Text = "Kembali ke DHCP";
        _rollbackButton.Text = "Rollback";
        var actionBar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
        foreach (Button button in new[] { _applyButton, _dhcpButton, _rollbackButton })
        {
            button.AutoSize = true;
            button.Padding = new Padding(8, 3, 8, 3);
            actionBar.Controls.Add(button);
        }

        // Own row with a fixed height (two lines), so the window does not jump while the text changes.
        _applyMessageLabel.Dock = DockStyle.Fill;
        _applyMessageLabel.Margin = new Padding(3, 2, 3, 2);
        _applyMessageLabel.AutoEllipsis = true;
        _applyMessageLabel.Text = "Pilih template, lalu klik APPLY.";

        // ---------- log panel ----------
        _logTextBox.Multiline = true;
        _logTextBox.ReadOnly = true;
        _logTextBox.ScrollBars = ScrollBars.Both;
        _logTextBox.WordWrap = false;
        _logTextBox.Dock = DockStyle.Fill;
        _logTextBox.Font = new Font("Consolas", 9f);
        _logTextBox.BackColor = SystemColors.Window;

        var logGroup = new GroupBox { Text = "Log", Dock = DockStyle.Fill, Padding = new Padding(6) };
        logGroup.Controls.Add(_logTextBox);

        // ---------- templates (own control, see TemplatePanel) ----------
        _templatePanel.Dock = DockStyle.Fill;
        _templatePanel.Margin = new Padding(0, 0, 0, 6);

        // ---------- root: rows stacked top to bottom; templates and log share the remaining space ----------
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            ColumnCount = 1,
            RowCount = 7,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 60f)); // templates
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // action bar
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f)); // apply message
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 40f)); // log

        root.Controls.Add(adapterBar, column: 0, row: 0);
        root.Controls.Add(_configLabel, column: 0, row: 1);
        root.Controls.Add(_detailsLabel, column: 0, row: 2);
        root.Controls.Add(_templatePanel, column: 0, row: 3);
        root.Controls.Add(actionBar, column: 0, row: 4);
        root.Controls.Add(_applyMessageLabel, column: 0, row: 5);
        root.Controls.Add(logGroup, column: 0, row: 6);

        // ---------- status strip ----------
        _dataDirectoryLabel.Spring = true; // takes the remaining width
        _dataDirectoryLabel.TextAlign = ContentAlignment.MiddleRight;
        _statusStrip.Items.AddRange([_adminStatusLabel, _lastApplyLabel, _dataDirectoryLabel]);

        // Order matters for docking: the Fill control is added first, the strips last.
        Controls.Add(root);
        Controls.Add(_statusStrip);
        Controls.Add(_menuStrip);

        ResumeLayout(performLayout: true);
    }
}
