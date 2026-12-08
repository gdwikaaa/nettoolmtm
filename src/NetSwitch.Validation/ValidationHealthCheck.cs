using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Validation;

/// <summary>
/// Diagnostics: runs the validator on a known-good and a known-bad template.
/// If either answer is wrong, the validator itself is broken.
/// </summary>
public sealed class ValidationHealthCheck : IHealthCheck
{
    private readonly ITemplateValidator _validator;

    public ValidationHealthCheck(ITemplateValidator validator)
    {
        _validator = validator;
    }

    public string ModuleName => LogTags.Validation;

    public Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        var good = new NetworkTemplate
        {
            Name = "health-check",
            IpAddress = "192.168.1.10",
            PrefixLength = 24,
            Gateway = "192.168.1.1",
            Dns1 = "8.8.8.8",
        };
        var bad = good with { Gateway = "10.0.0.1" }; // other subnet → must be rejected

        bool goodPasses = _validator.Validate(good).Count == 0;
        bool badFails = _validator.Validate(bad).Count > 0;

        HealthResult result = goodPasses && badFails
            ? new HealthResult(ModuleName, HealthStatus.Ok, "Validator berfungsi normal.")
            : new HealthResult(ModuleName, HealthStatus.Error, "Validator memberi hasil yang salah pada template uji.",
                $"goodPasses={goodPasses}, badFails={badFails}");

        return Task.FromResult(result);
    }
}
