using TokenCoffee.App;

namespace TokenCoffee.Tests;

public sealed class DiagnosticsExportPathsTests
{
    [Fact]
    public void DefaultForecastDiagnosticsPathUsesTimestampedJsonFileName()
    {
        var path = DiagnosticsExportPaths.DefaultForecastDiagnosticsPath(
            new DateTimeOffset(2026, 6, 11, 9, 8, 7, TimeSpan.Zero));

        Assert.EndsWith(
            Path.Combine("TokenCoffee", "Diagnostics", "TokenCoffee-ForecastDiagnostics-20260611-090807.json"),
            path);
    }
}
