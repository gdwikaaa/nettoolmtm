using NetSwitch.Core.Models;

namespace NetSwitch.Validation.Tests;

public class ValidationHealthCheckTests
{
    [Fact]
    public async Task RealValidator_IsHealthy()
    {
        var check = new ValidationHealthCheck(new TemplateValidator());

        HealthResult result = await check.CheckAsync();

        Assert.Equal(HealthStatus.Ok, result.Status);
        Assert.Equal("VAL", result.ModuleName);
    }
}
