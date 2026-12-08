namespace NetSwitch.App.Forms;

/// <summary>Layout of PingForm, written in code. Only creates and arranges controls.</summary>
public partial class PingForm
{
    private readonly TextBox _hostTextBox = new();
    private readonly NumericUpDown _countNumeric = new();
    private readonly CheckBox _continuousCheckBox = new();
    private readonly NumericUpDown _timeoutNumeric = new();
    private readonly Button _startButton = new();
    private readonly Button _stopButton = new();
    private readonly Button _clearButton = new();
    private readonly ListView _resultsListView = new();
    private readonly Label _statisticsLabel = new();

    private void BuildLayout()
    {
        SuspendLayout();

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Ping — NetSwitch";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(720, 400);
        ClientSize = new Size(860, 520);

        // ---------- input bar ----------
        _hostTextBox.Width = 220;
        _hostTextBox.PlaceholderText = "IP atau hostname";

        _countNumeric.Minimum = 1;
        _countNumeric.Maximum = 1000;
        _countNumeric.Value = 4;
        _countNumeric.Width = 60;

        _continuousCheckBox.Text = "Terus-menerus (ping -t)";
        _continuousCheckBox.AutoSize = true;

        _timeoutNumeric.Minimum = 100;
        _timeoutNumeric.Maximum = 10000;
        _timeoutNumeric.Increment = 100;
        _timeoutNumeric.Value = 1000;
        _timeoutNumeric.Width = 70;

        _startButton.Text = "▶ Start";
        _startButton.AutoSize = true;
        _stopButton.Text = "■ Stop";
        _stopButton.AutoSize = true;
        _stopButton.Enabled = false;
        _clearButton.Text = "Bersihkan";
        _clearButton.AutoSize = true;

        var inputBar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0, 0, 0, 6) };
        inputBar.Controls.AddRange(
        [
            Caption("Host:"), _hostTextBox,
            Caption("Jumlah:"), _countNumeric,
            _continuousCheckBox,
            Caption("Timeout (ms):"), _timeoutNumeric,
            _startButton, _stopButton, _clearButton,
        ]);
        foreach (Control control in inputBar.Controls)
        {
            control.Anchor = AnchorStyles.Left;
        }

        // ---------- results table ----------
        _resultsListView.View = View.Details;
        _resultsListView.FullRowSelect = true;
        _resultsListView.GridLines = true;
        _resultsListView.ShowItemToolTips = true; // hover a row to read a long error message
        _resultsListView.Dock = DockStyle.Fill;
        _resultsListView.Columns.Add("No", 50, HorizontalAlignment.Right);
        _resultsListView.Columns.Add("Waktu", 80);
        _resultsListView.Columns.Add("Host", 150);
        _resultsListView.Columns.Add("Status", 220);
        _resultsListView.Columns.Add("Waktu balas", 90, HorizontalAlignment.Right);
        _resultsListView.Columns.Add("TTL", 50, HorizontalAlignment.Right);
        _resultsListView.Columns.Add("Balasan dari", 150);

        // ---------- statistics ----------
        _statisticsLabel.AutoSize = true;
        _statisticsLabel.Font = new Font(Font, FontStyle.Bold);
        _statisticsLabel.Margin = new Padding(3, 8, 3, 0);
        _statisticsLabel.Text = "Belum ada ping.";

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(inputBar, 0, 0);
        root.Controls.Add(_resultsListView, 0, 1);
        root.Controls.Add(_statisticsLabel, 0, 2);

        Controls.Add(root);
        AcceptButton = _startButton; // Enter in the host box = Start

        ResumeLayout(performLayout: true);
    }

    private static Label Caption(string text) =>
        new() { Text = text, AutoSize = true, Margin = new Padding(8, 0, 3, 0) };
}
