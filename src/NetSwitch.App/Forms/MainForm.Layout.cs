namespace NetSwitch.App.Forms;

/// <summary>
/// Layout of MainForm, written in code (no Visual Studio designer).
/// Only creates and arranges controls — no logic here.
/// </summary>
public partial class MainForm
{
    private readonly Label _titleLabel = new();
    private readonly Label _adminStatusLabel = new();

    private void BuildLayout()
    {
        Text = "NetSwitch";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(640, 400);
        ClientSize = new Size(900, 600);

        _titleLabel.Text = "NetSwitch — scaffold (M0)";
        _titleLabel.AutoSize = true;
        _titleLabel.Font = new Font(Font.FontFamily, 14f, FontStyle.Bold);

        _adminStatusLabel.AutoSize = true;

        // One column, rows stacked top to bottom; the last row takes the remaining space.
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            ColumnCount = 1,
            RowCount = 3,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        root.Controls.Add(_titleLabel, column: 0, row: 0);
        root.Controls.Add(_adminStatusLabel, column: 0, row: 1);

        Controls.Add(root);
    }
}
