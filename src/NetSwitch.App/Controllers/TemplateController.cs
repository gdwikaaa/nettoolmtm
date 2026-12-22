using NetSwitch.Common.Net;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Controllers;

/// <summary>
/// Logic behind the template list: load, filter, save, delete, duplicate, and display text.
/// The list in memory only changes after the file was saved, so screen and file never differ.
/// </summary>
public sealed class TemplateController
{
    private readonly ITemplateRepository _repository;
    private readonly ITemplateValidator _validator;
    private readonly IAppLogger _logger;
    private List<NetworkTemplate> _templates = [];
    private bool _isLoaded;

    public TemplateController(ITemplateRepository repository, ITemplateValidator validator, IAppLogger logger)
    {
        _repository = repository;
        _validator = validator;
        _logger = logger;
    }

    public IReadOnlyList<string> Groups => _templates
        .Select(t => t.Group)
        .OfType<string>()
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Null = OK, otherwise the error to show.</summary>
    public async Task<AppError?> LoadAsync()
    {
        Result<IReadOnlyList<NetworkTemplate>> result = await _repository.LoadAsync();
        _isLoaded = result.Ok;
        _templates = result.Ok ? result.Value!.ToList() : [];
        return result.Error;
    }

    /// <param name="search">Matches name, group, description, IP or VLAN ID; empty = everything.</param>
    /// <param name="group">Null = all groups.</param>
    public IReadOnlyList<NetworkTemplate> Filter(string search, string? group)
    {
        search = search.Trim();
        return _templates
            .Where(t => group is null || string.Equals(t.Group, group, StringComparison.OrdinalIgnoreCase))
            .Where(t => new[] { t.Name, t.Group, t.Description, t.IpAddress, t.VlanId.ToString() }
                .Any(text => text?.Contains(search, StringComparison.OrdinalIgnoreCase) == true))
            .ToList();
    }

    public NetworkTemplate CreateNew() => new() { SortOrder = NextSortOrder() };

    /// <summary>Copy with a new id and a free name: "X (salinan)", "X (salinan 2)", …</summary>
    public NetworkTemplate CreateDuplicate(NetworkTemplate source)
    {
        string name = $"{source.Name} (salinan)";
        for (int n = 2; _templates.Any(t => string.Equals(t.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)); n++)
        {
            name = $"{source.Name} (salinan {n})";
        }

        return source with { Id = Guid.NewGuid(), Name = name, SortOrder = NextSortOrder() };
    }

    public IReadOnlyList<ValidationError> Validate(NetworkTemplate template) => _validator.Validate(template, _templates);

    /// <summary>Adds the template, or replaces the one with the same id. Null = OK.</summary>
    public Task<AppError?> SaveAsync(NetworkTemplate template)
    {
        if (Validate(template).FirstOrDefault() is { } invalid)
        {
            return Task.FromResult<AppError?>(invalid.Error);
        }

        List<NetworkTemplate> updated = [.. _templates]; // copy
        int index = updated.FindIndex(t => t.Id == template.Id);
        if (index >= 0)
        {
            updated[index] = template;
        }
        else
        {
            updated.Add(template);
        }

        return StoreAsync(updated, $"Template '{template.Name}' {(index >= 0 ? "updated" : "added")}");
    }

    public Task<AppError?> DeleteAsync(NetworkTemplate template) =>
        StoreAsync(_templates.Where(t => t.Id != template.Id).ToList(), $"Template '{template.Name}' deleted");

    private async Task<AppError?> StoreAsync(List<NetworkTemplate> updated, string logMessage)
    {
        if (!_isLoaded)
        {
            // Saving now would replace a file that could not be read with an (almost) empty one.
            return new AppError(ErrorCodes.Tpl.SaveFailed, "Daftar template belum berhasil dimuat, jadi tidak bisa disimpan.");
        }

        Result<bool> result = await _repository.SaveAsync(updated);
        if (result.Ok)
        {
            _templates = updated;
            _logger.Info(LogTags.Ui, logMessage);
        }

        return result.Error;
    }

    private int NextSortOrder() => _templates.Count == 0 ? 1 : _templates.Max(t => t.SortOrder) + 1;

    // ---------- display text ----------

    public static string FormatIp(NetworkTemplate t) => t.UseDhcp ? "DHCP" : $"{t.IpAddress}/{t.PrefixLength}";

    public static string FormatVlan(NetworkTemplate t) => t.VlanId == 0 ? "—" : t.VlanId.ToString();

    public string FormatDetails(NetworkTemplate t)
    {
        var lines = new List<string> { t.Name };
        if (!string.IsNullOrWhiteSpace(t.Description))
        {
            lines.Add(t.Description);
        }
        lines.Add("");

        if (t.UseDhcp)
        {
            lines.Add("IP       : DHCP (otomatis)");
        }
        else
        {
            string mask = t.PrefixLength is >= 1 and <= 32 ? IpHelper.PrefixToMask(t.PrefixLength) : "?";
            lines.Add($"IP       : {t.IpAddress}");
            lines.Add($"Mask     : {mask} (/{t.PrefixLength})");
            lines.Add($"Gateway  : {(string.IsNullOrWhiteSpace(t.Gateway) ? "tanpa gateway" : t.Gateway)}");
        }

        string[] dns = t.DnsAuto ? [] : new[] { t.Dns1, t.Dns2 }.Where(d => !string.IsNullOrWhiteSpace(d)).OfType<string>().ToArray();
        lines.Add($"DNS      : {(dns.Length == 0 ? "otomatis" : string.Join(", ", dns))}");
        lines.Add($"VLAN     : {(t.VlanId == 0 ? "0 (tanpa tag)" : t.VlanId)}");
        lines.Add($"Ping     : {FormatPing(t)}");

        // Possible after editing templates.json by hand.
        lines.AddRange(Validate(t).Select(e => $"⚠ {e.Error}"));
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatPing(NetworkTemplate t) =>
        !t.PingAfterApply ? "tidak" : t.PingTargets.Count > 0 ? string.Join(", ", t.PingTargets) : "gateway";
}
