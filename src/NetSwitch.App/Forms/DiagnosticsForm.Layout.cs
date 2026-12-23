namespace NetSwitch.App.Forms;

/// <summary>Layout of DiagnosticsForm, written in code. Only creates and arranges controls.</summary>
public partial class DiagnosticsForm
{
    private readonly Label _summaryLabel = new();
    private readonly ListView _listView = new();
    private readonly TextBox _detailTextBox = new();
    private readonly Button _copyButton = new();
    private readonly Button _rerunButton = new();
    private readonly Button _closeButton = new();

    private void BuildLayout()
    {
        SuspendLayout();

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Diagnostik — NetSwitch";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        MinimumSize = new Size(640, 420);
        ClientSize = new Size(860, 500);

        _summaryLabel.AutoSize = true;
        _summaryLabel.Font = new Font(Font, FontStyle.Bold);
        _summaryLabel.Margin = new Padding(3, 3, 3, 8);

        _listView.Dock = DockStyle.Fill;
        _listView.View = View.Details;
        _listView.FullRowSelect = true;
        _listView.MultiSelect = false;
        _listView.HideSelection = false;
        _listView.ShowItemToolTips = true;
        _listView.Columns.Add("Status", 100);
        _listView.Columns.Add("Modul", 140);
        _listView.Columns.Add("Hasil", 570);

        _detailTextBox.Dock = DockStyle.Fill;
        _detailTextBox.Multiline = true;
        _detailTextBox.ReadOnly = true;
        _detailTextBox.ScrollBars = ScrollBars.Vertical;
        _detailTextBox.BackColor = SystemColors.Window;
        _detailTextBox.PlaceholderText = "Klik baris di atas untuk melihat detail.";

        _copyButton.Text = "Copy laporan";
        _rerunButton.Text = "Cek ulang";
        _closeButton.Text = "Tutup";
        _closeButton.DialogResult = DialogResult.Cancel;
        var buttonBar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
        foreach (Button button in new[] { _copyButton, _rerunButton, _closeButton })
        {
            button.AutoSize = true;
            buttonBar.Controls.Add(button);
        }

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 70f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 30f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(_summaryLabel, 0, 0);
        root.Controls.Add(_listView, 0, 1);
        root.Controls.Add(_detailTextBox, 0, 2);
        root.Controls.Add(buttonBar, 0, 3);
        Controls.Add(root);
        CancelButton = _closeButton;

        ResumeLayout(performLayout: true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _closing.Dispose();
        }
        base.Dispose(disposing);
    }
}
