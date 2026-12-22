using NetSwitch.Core.Errors;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Controllers;

/// <summary>Raw content of the editor's input fields.</summary>
public sealed record TemplateInput(
    string Name, string Group, string Description, bool UseDhcp, string IpAddress, int PrefixLength, string Gateway,
    string Dns1, string Dns2, int VlanId, bool PingAfterApply, string PingTargets);

/// <summary>Logic behind TemplateEditorForm: turns the input into a template, validates it and saves it.</summary>
public sealed class TemplateEditorController
{
    private static readonly char[] Separators = [',', ';', ' ', '\r', '\n', '\t'];

    private readonly TemplateController _templates;

    public TemplateEditorController(TemplateController templates, NetworkTemplate original, bool isNew)
    {
        _templates = templates;
        Original = original;
        IsNew = isNew;
    }

    public NetworkTemplate Original { get; }
    public bool IsNew { get; }
    public IReadOnlyList<string> Groups => _templates.Groups;

    public NetworkTemplate ToTemplate(TemplateInput input)
    {
        string? dns1 = NullIfBlank(input.Dns1);
        string? dns2 = NullIfBlank(input.Dns2);

        // `with` keeps what the form does not show (Id, SortOrder).
        return Original with
        {
            Name = input.Name.Trim(),
            Group = NullIfBlank(input.Group),
            Description = NullIfBlank(input.Description),
            UseDhcp = input.UseDhcp,
            IpAddress = input.UseDhcp ? null : NullIfBlank(input.IpAddress),
            PrefixLength = input.PrefixLength,
            Gateway = input.UseDhcp ? null : NullIfBlank(input.Gateway),
            DnsAuto = dns1 is null && dns2 is null,
            Dns1 = dns1,
            Dns2 = dns2,
            VlanId = input.VlanId,
            PingAfterApply = input.PingAfterApply,
            PingTargets = input.PingTargets.Split(Separators, StringSplitOptions.RemoveEmptyEntries),
        };
    }

    /// <summary>First problem per field; key = property name of NetworkTemplate.</summary>
    public IReadOnlyDictionary<string, string> Validate(TemplateInput input) =>
        _templates.Validate(ToTemplate(input))
            .GroupBy(e => e.Field)
            .ToDictionary(g => g.Key, g => g.First().Error.ToString());

    /// <summary>Null = saved.</summary>
    public Task<AppError?> SaveAsync(TemplateInput input) => _templates.SaveAsync(ToTemplate(input));

    private static string? NullIfBlank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
