using TokenCoffee.Core.Quota;

namespace TokenCoffee.Tests;

public sealed class DemoQuotaDataTests
{
    [Fact]
    public async Task BundledDemoDataProducesExpectedDashboardValues()
    {
        var data = await DemoQuotaData.LoadAsync(BundledDemoDataPath());
        var scenario = data.MakeScenario(DemoQuotaData.ReferenceDate(deterministic: true));
        var projection = QuotaProjectionEngine.Make(scenario.Snapshot, scenario.Samples, scenario.Now);

        Assert.Equal(72, scenario.Snapshot.Secondary?.UsedPercent);
        Assert.Equal(45, scenario.Snapshot.Primary?.UsedPercent);
        Assert.Equal(QuotaPaceState.SlowDown, projection.PaceState);
        Assert.Equal(104, Math.Round(projection.LowProjectedWeeklyUsedPercentAtReset!.Value));
        Assert.Equal(147, Math.Round(projection.HighProjectedWeeklyUsedPercentAtReset!.Value));
        Assert.NotNull(projection.CycleRunForecast);
        Assert.NotEmpty(projection.CycleRunForecast.HighLineSegments);
        Assert.Equal("codex", scenario.Samples.Last().LimitId);
    }

    private static string BundledDemoDataPath()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        return Path.Combine(root, "src", "TokenCoffee.App", "Resources", "DemoQuotaData.json");
    }
}
