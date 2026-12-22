namespace NetSwitch.App.Forms;

/// <summary>Layout of TemplatePanel, written in code. Only creates and arranges controls.</summary>
public partial class TemplatePanel
{
    private readonly TextBox _searchTextBox = new();
    private readonly ComboBox _groupComboBox = new();
    private readonly ListView _listView = new();
    private readonly TextBox _detailsTextBox = new();
    private readonly Button _newButton = new();
    private readonly Button _editButton = new();
    private readonly Button _duplicateButton = new();
    private readonly Button _deleteButton = new();

    private void BuildLayout()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        // ---------- filter ----------
        _searchTextBox.Width = 200;
        _searchTextBox.PlaceholderText = "nama, IP, atau VLAN";
        _groupComboBox.Width = 150;
        _groupComboBox.DropDownStyle = ComboBoxStyle.DropDownList;

        var filterBar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
        filterBar.Controls.AddRange([Caption("Cari:"), _searchTextBox, Caption("Grup:"), _groupComboBox]);
        foreach (Control control in filterBar.Controls)
        {
            control.Anchor = AnchorStyles.Left;
        }

        // ---------- list ----------
        _listView.Dock = DockStyle.Fill;
        _listView.View = View.Details;
        _listView.FullRowSelect = true;
        _listView.MultiSelect = false;
        _listView.HideSelection = false; // keep the selection visible when another control has focus
        _listView.Columns.Add("Nama", 220);
        _listView.Columns.Add("Grup", 100);
        _listView.Columns.Add("IP", 150);
        _listView.Columns.Add("VLAN", 60, HorizontalAlignment.Right);

        // ---------- details + buttons ----------
        _detailsTextBox.Dock = DockStyle.Fill;
        _detailsTextBox.Multiline = true;
        _detailsTextBox.ReadOnly = true;
        _detailsTextBox.ScrollBars = ScrollBars.Vertical;
        _detailsTextBox.Font = new Font("Consolas", 9.5f);
        _detailsTextBox.BackColor = SystemColors.Window;

        _newButton.Text = "+ Baru";
        _editButton.Text = "Edit";
        _duplicateButton.Text = "Duplikat";
        _deleteButton.Text = "Hapus";
        var buttonBar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
        foreach (Button button in new[] { _newButton, _editButton, _duplicateButton, _deleteButton })
        {
            button.AutoSize = true;
            buttonBar.Controls.Add(button);
        }

        // ---------- two columns: list | details ----------
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        table.Controls.Add(filterBar, 0, 0);
        table.Controls.Add(buttonBar, 1, 0);
        table.Controls.Add(_listView, 0, 1);
        table.Controls.Add(_detailsTextBox, 1, 1);

        var group = new GroupBox { Text = "Template", Dock = DockStyle.Fill, Padding = new Padding(6) };
        group.Controls.Add(table);
        Controls.Add(group);

        ResumeLayout(performLayout: true);
    }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 0, 3, 0) };
}
