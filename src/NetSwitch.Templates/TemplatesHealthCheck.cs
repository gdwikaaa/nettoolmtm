using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Templates;

/// <summary>Diagnostics: can templates.json be read, and is every template valid?</summary>
public sealed class TemplatesHealthCheck : IHealthCheck
{
    private readonly ITemplateRepository _repository;
    private readonly ITemplateValidator _validator;

    public TemplatesHealthCheck(ITemplateRepository repository, ITemplateValidator validator)
    {
        _repository = repository;
        _validator = validator;
    }

    public string ModuleName => LogTags.Templates;

    public async Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        Result<IReadOnlyList<NetworkTemplate>> result = await _repository.LoadAsync(ct).ConfigureAwait(false);
        if (!result.Ok)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, result.Error!.ToString(), result.Error.Detail);
        }

        IReadOnlyList<NetworkTemplate> all = result.Value!;
        List<string> invalid = all.Where(t => _validator.Validate(t, all).Count > 0).Select(t => t.Name).ToList();

        return invalid.Count == 0
            ? new HealthResult(ModuleName, HealthStatus.Ok, $"{all.Count} template terbaca, semua valid.")
            : new HealthResult(ModuleName, HealthStatus.Warning, $"{invalid.Count} dari {all.Count} template tidak valid.", string.Join("; ", invalid));
    }
}
