using System.Text.Json;
using TokenCoffee.Core.Quota;

namespace TokenCoffee.Tests;

public sealed class QuotaForecastDiagnosticExporterTests
{
    [Fact]
    public async Task BundledDemoDiagnosticsExposeProjectionAndInputSummary()
    {
        var data = await DemoQuotaData.LoadAsync(BundledDemoDataPath());
        var scenario = data.MakeScenario(DemoQuotaData.ReferenceDate(deterministic: true));

        var diagnostics = QuotaForecastDiagnosticExporter.MakeDiagnosticsData(
            scenario.Snapshot,
            scenario.Samples,
            scenario.Now,
            "local",
            scenario.Now);
        using var document = JsonDocument.Parse(diagnostics);
        var root = document.RootElement;
        var projection = root.GetProperty("projection");
        var samples = root.GetProperty("samples");
        var forecast = projection.GetProperty("cycleRunForecast");

        Assert.Equal("local", root.GetProperty("syncStatus").GetString());
        Assert.Equal(72, projection.GetProperty("currentWeeklyUsedPercent").GetDouble());
        Assert.Equal("SlowDown", projection.GetProperty("paceState").GetString());
        Assert.Equal(104, Math.Round(projection.GetProperty("lowProjectedWeeklyUsedPercentAtReset").GetDouble()));
        Assert.Equal(147, Math.Round(projection.GetProperty("highProjectedWeeklyUsedPercentAtReset").GetDouble()));
        Assert.True(forecast.GetProperty("lineSegmentCount").GetInt32() > 0);
        Assert.True(forecast.GetProperty("highLineSegmentCount").GetInt32() > 0);
        Assert.True(forecast.GetProperty("corridorPointCount").GetInt32() > 0);
        Assert.Equal(scenario.Samples.Count, samples.GetProperty("storedSampleCount").GetInt32());
        Assert.Equal(scenario.Samples.Count, samples.GetProperty("currentWindowSampleCount").GetInt32());
        Assert.True(samples.GetProperty("inputSampleCount").GetInt32() >= scenario.Samples.Count);
        Assert.True(samples.GetProperty("lastInputOffsetSeconds").GetDouble() > 0);
    }

    [Fact]
    public void DiagnosticsFilterSamplesToCurrentLimitAndReset()
    {
        var start = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var reset = start.AddDays(7);
        var now = start.AddHours(3);
        var snapshot = Snapshot(10, reset);
        var samples = new[]
        {
            Sample(start.AddHours(1), 1, reset, "codex"),
            Sample(start.AddHours(2), 2, reset.AddMinutes(1), "codex"),
            Sample(start.AddHours(2), 3, reset, "other"),
            Sample(now.AddMinutes(1), 4, reset, "codex")
        };

        var diagnostics = QuotaForecastDiagnosticExporter.MakeDiagnosticsData(snapshot, samples, now);
        using var document = JsonDocument.Parse(diagnostics);
        var summary = document.RootElement.GetProperty("samples");

        Assert.Equal(4, summary.GetProperty("storedSampleCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("currentWindowSampleCount").GetInt32());
        Assert.Equal(2, summary.GetProperty("inputSampleCount").GetInt32());
    }

    private static string BundledDemoDataPath()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        return Path.Combine(root, "src", "TokenCoffee.App", "Resources", "DemoQuotaData.json");
    }

    private static TokenCoffee.Core.Codex.RateLimitSnapshot Snapshot(double usedPercent, DateTimeOffset reset)
    {
        return new TokenCoffee.Core.Codex.RateLimitSnapshot(
            "codex",
            "Codex",
            new TokenCoffee.Core.Codex.RateLimitWindow(5, 300, reset.AddHours(-1).ToUnixTimeSeconds()),
            new TokenCoffee.Core.Codex.RateLimitWindow(usedPercent, 10_080, reset.ToUnixTimeSeconds()),
            null,
            "pro",
            null);
    }

    private static QuotaSample Sample(DateTimeOffset capturedAt, double usedPercent, DateTimeOffset reset, string limitId)
    {
        return new QuotaSample(
            QuotaSample.Normalize(capturedAt),
            limitId,
            limitId,
            usedPercent,
            10_080,
            QuotaSample.Normalize(reset),
            5,
            300,
            QuotaSample.Normalize(capturedAt.AddHours(5)),
            "pro",
            null);
    }
}
