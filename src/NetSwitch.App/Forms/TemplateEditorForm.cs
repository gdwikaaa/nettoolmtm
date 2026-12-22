using NetSwitch.App.Controllers;
using NetSwitch.Common.Net;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Forms;

/// <summary>Create/edit one template. Wrong fields get a red icon while typing; DialogResult.OK = saved.</summary>
public partial class TemplateEditorForm : Form
{
    private readonly TemplateEditorController _controller;
    private readonly Dictionary<string, Control> _fields; // template property name → input control
    private readonly HashSet<string> _touched = [];
    private bool _showAllErrors;

    public TemplateEditorForm(TemplateEditorController controller)
    {
        _controller = controller;
        BuildLayout();
        Text = controller.IsNew ? "Template baru — NetSwitch" : "Edit template — NetSwitch";
        _groupComboBox.Items.AddRange(controller.Groups.ToArray<object>());
        FillFrom(controller.Original);

        _fields = new Dictionary<string, Control>
        {
            [nameof(NetworkTemplate.Name)] = _nameTextBox,
            [nameof(NetworkTemplate.IpAddress)] = _ipTextBox,
            [nameof(NetworkTemplate.PrefixLength)] = _prefixNumeric,
            [nameof(NetworkTemplate.Gateway)] = _gatewayTextBox,
            [nameof(NetworkTemplate.Dns1)] = _dns1TextBox,
            [nameof(NetworkTemplate.Dns2)] = _dns2TextBox,
            [nameof(NetworkTemplate.VlanId)] = _vlanNumeric,
            [nameof(NetworkTemplate.PingTargets)] = _pingTargetsTextBox,
        };
        foreach ((string field, Control control) in _fields)
        {
            control.TextChanged += (_, _) => OnInputChanged(field);
        }

        _dhcpCheckBox.CheckedChanged += (_, _) => UpdateEnabledState();
        _pingCheckBox.CheckedChanged += (_, _) => UpdateEnabledState();
        _saveButton.Click += async (_, _) => await SaveAsync();

        // A new template starts empty: do not show red icons before the user typed something.
        _showAllErrors = !controller.IsNew;
        UpdateEnabledState();
    }

    private void FillFrom(NetworkTemplate t)
    {
        _nameTextBox.Text = t.Name;
        _groupComboBox.Text = t.Group;
        _descriptionTextBox.Text = t.Description;
        _dhcpCheckBox.Checked = t.UseDhcp;
        _ipTextBox.Text = t.IpAddress;
        _prefixNumeric.Value = Math.Clamp(t.PrefixLength, 1, 32);
        _gatewayTextBox.Text = t.Gateway;
        _dns1TextBox.Text = t.DnsAuto ? "" : t.Dns1;
        _dns2TextBox.Text = t.DnsAuto ? "" : t.Dns2;
        _vlanNumeric.Value = Math.Clamp(t.VlanId, 0, 4094);
        _pingCheckBox.Checked = t.PingAfterApply;
        _pingTargetsTextBox.Text = string.Join(", ", t.PingTargets);
    }

    private TemplateInput ReadInput() => new(
        _nameTextBox.Text, _groupComboBox.Text, _descriptionTextBox.Text, _dhcpCheckBox.Checked,
        _ipTextBox.Text, (int)_prefixNumeric.Value, _gatewayTextBox.Text, _dns1TextBox.Text, _dns2TextBox.Text,
        (int)_vlanNumeric.Value, _pingCheckBox.Checked, _pingTargetsTextBox.Text);

    private void OnInputChanged(string field)
    {
        _touched.Add(field);
        ShowErrors();
    }

    private void UpdateEnabledState()
    {
        bool isStatic = !_dhcpCheckBox.Checked;
        _ipTextBox.Enabled = isStatic;
        _prefixNumeric.Enabled = isStatic;
        _gatewayTextBox.Enabled = isStatic;
        _pingTargetsTextBox.Enabled = _pingCheckBox.Checked;
        ShowErrors();
    }

    /// <summary>Returns the first field with an error (visible or not), or null when everything is valid.</summary>
    private Control? ShowErrors()
    {
        _maskLabel.Text = "= " + IpHelper.PrefixToMask((int)_prefixNumeric.Value);

        IReadOnlyDictionary<string, string> errors = _controller.Validate(ReadInput());
        foreach ((string field, Control control) in _fields)
        {
            bool visible = _showAllErrors || _touched.Contains(field);
            _errorProvider.SetError(control, visible ? errors.GetValueOrDefault(field, "") : "");
        }

        return _fields.Where(f => errors.ContainsKey(f.Key)).Select(f => f.Value).FirstOrDefault();
    }

    private async Task SaveAsync()
    {
        _showAllErrors = true;
        if (ShowErrors() is { } wrongField)
        {
            _messageLabel.Text = "Perbaiki isian bertanda merah: " + _errorProvider.GetError(wrongField);
            wrongField.Focus();
            return;
        }

        _saveButton.Enabled = false;
        AppError? error = await _controller.SaveAsync(ReadInput());
        _saveButton.Enabled = true;

        if (error is null)
        {
            DialogResult = DialogResult.OK; // also closes the dialog
        }
        else
        {
            _messageLabel.Text = error.ToString(); // stays open, so the input is not lost
        }
    }
}
