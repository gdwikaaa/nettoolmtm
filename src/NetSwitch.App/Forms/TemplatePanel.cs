using NetSwitch.App.Controllers;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Forms;

/// <summary>
/// Template list + details + edit buttons, shown inside MainForm.
/// A UserControl is a reusable block of controls; it keeps MainForm small.
/// </summary>
public partial class TemplatePanel : UserControl
{
    private const string AllGroups = "Semua";

    private readonly TemplateController _controller;
    private bool _isFilling; // true while the list/combo is refilled → ignore selection events

    public TemplatePanel(TemplateController controller)
    {
        _controller = controller;
        BuildLayout();

        Load += async (_, _) => await LoadTemplatesAsync();
        _searchTextBox.TextChanged += (_, _) => RefreshList(SelectedTemplate?.Id);
        _groupComboBox.SelectedIndexChanged += (_, _) => RefreshList(SelectedTemplate?.Id);
        _listView.SelectedIndexChanged += (_, _) => ShowSelected();
        _listView.ItemActivate += (_, _) => EditSelected(); // double-click or Enter
        _newButton.Click += (_, _) => OpenEditor(_controller.CreateNew(), isNew: true);
        _editButton.Click += (_, _) => EditSelected();
        _duplicateButton.Click += (_, _) => DuplicateSelected();
        _deleteButton.Click += async (_, _) => await DeleteSelectedAsync();
    }

    /// <summary>Raised when another template (or none) is selected, so MainForm can enable APPLY.</summary>
    public event Action? SelectedTemplateChanged;

    public NetworkTemplate? SelectedTemplate =>
        _listView.SelectedItems.Count == 0 ? null : (NetworkTemplate)_listView.SelectedItems[0].Tag!;

    private async Task LoadTemplatesAsync()
    {
        AppError? error = await _controller.LoadAsync();
        RefreshAll(selectId: null);
        if (error is not null)
        {
            _newButton.Enabled = false;
            _detailsTextBox.Text = $"{error}{Environment.NewLine}{Environment.NewLine}Perbaiki file, lalu buka ulang NetSwitch.";
        }
    }

    private void EditSelected()
    {
        if (SelectedTemplate is { } template)
        {
            OpenEditor(template, isNew: false);
        }
    }

    private void DuplicateSelected()
    {
        if (SelectedTemplate is { } template)
        {
            OpenEditor(_controller.CreateDuplicate(template), isNew: true);
        }
    }

    private void OpenEditor(NetworkTemplate template, bool isNew)
    {
        using var form = new TemplateEditorForm(new TemplateEditorController(_controller, template, isNew));
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            if (isNew)
            {
                _searchTextBox.Clear(); // otherwise the new template could be hidden by the filter
                _groupComboBox.SelectedIndex = 0;
            }
            RefreshAll(template.Id);
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (SelectedTemplate is not { } template
            || MessageBox.Show(this, $"Hapus template '{template.Name}'?", "Konfirmasi",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK)
        {
            return;
        }

        AppError? error = await _controller.DeleteAsync(template);
        RefreshAll(selectId: null);
        if (error is not null)
        {
            MessageBox.Show(this, error.ToString(), "NetSwitch", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Refills the group filter (groups may have changed) and the list.</summary>
    private void RefreshAll(Guid? selectId)
    {
        string? previous = _groupComboBox.SelectedItem as string;
        _isFilling = true;
        _groupComboBox.Items.Clear();
        _groupComboBox.Items.Add(AllGroups);
        _groupComboBox.Items.AddRange(_controller.Groups.ToArray<object>());
        _groupComboBox.SelectedIndex = Math.Max(0, previous is null ? 0 : _groupComboBox.Items.IndexOf(previous));
        _isFilling = false;
        RefreshList(selectId);
    }

    private void RefreshList(Guid? selectId)
    {
        if (_isFilling)
        {
            return;
        }

        string? group = _groupComboBox.SelectedIndex <= 0 ? null : (string)_groupComboBox.SelectedItem!;
        _isFilling = true;
        _listView.BeginUpdate();
        _listView.Items.Clear();
        foreach (NetworkTemplate template in _controller.Filter(_searchTextBox.Text, group))
        {
            _listView.Items.Add(new ListViewItem(
                [template.Name, template.Group ?? "", TemplateController.FormatIp(template), TemplateController.FormatVlan(template)])
            {
                Tag = template,
                Selected = template.Id == selectId,
            });
        }
        _listView.EndUpdate();
        _isFilling = false;
        ShowSelected();
    }

    private void ShowSelected()
    {
        if (_isFilling)
        {
            return;
        }

        NetworkTemplate? template = SelectedTemplate;
        _detailsTextBox.Text = template is null ? "Pilih template di sebelah kiri." : _controller.FormatDetails(template);
        _editButton.Enabled = template is not null;
        _duplicateButton.Enabled = template is not null;
        _deleteButton.Enabled = template is not null;
        SelectedTemplateChanged?.Invoke();
    }
}
