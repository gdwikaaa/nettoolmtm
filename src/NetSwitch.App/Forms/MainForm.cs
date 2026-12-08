namespace NetSwitch.App.Forms;

/// <summary>
/// Main window. Kept thin: event handlers only call a controller (added in later milestones).
/// Controls and layout live in MainForm.Layout.cs.
/// </summary>
public partial class MainForm : Form
{
    public MainForm(bool isAdministrator, string dataDirectory)
    {
        BuildLayout();

        _adminStatusLabel.Text = isAdministrator
            ? "Administrator: Ya ✓"
            : "Administrator: Tidak ✗ — jalankan ulang sebagai Administrator";
        _dataDirectoryLabel.Text = $"Folder data: {dataDirectory}";
    }
}
