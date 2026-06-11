using TokenCoffee.Core.Codex;
using TokenCoffee.Core.Quota;

namespace TokenCoffee.Tests;

public sealed class QuotaProjectionTests
{
    [Fact]
    public void FallbackProjectionUsesElapsedWindowFraction()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1_000);
        var reset = start.AddMinutes(10_080);
        var now = start.AddMinutes(10_080 / 2);
        var projection = QuotaProjectionEngine.Make(Snapshot(30, reset), [], now);

        Assert.Equal(30, projection.CurrentWeeklyUsedPercent);
        Assert.Equal(50, projection.IdealWeeklyUsedPercent!.Value, 0.001);
        Assert.Equal(60, projection.ProjectedWeeklyUsedPercentAtReset!.Value, 0.001);
        Assert.Equal(QuotaPaceState.Fine, projection.PaceState);
        Assert.Null(projection.CycleRunForecast);
    }

    [Fact]
    public void FlatObservedTrendIsFineEvenWhenAheadOfLinearBudget()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1_000);
        var reset = start.AddMinutes(10_080);
        var now = start.AddHours(24);
        var snapshot = Snapshot(28, reset);
        var samples = new[]
        {
            Sample(now.AddHours(-1), 28, reset),
            Sample(now, 28, reset)
        };

        var projection = QuotaProjectionEngine.Make(snapshot, samples, now);

        Assert.Equal(14.286, projection.IdealWeeklyUsedPercent!.Value, 0.001);
        Assert.Equal(28, projection.ProjectedWeeklyUsedPercentAtReset!.Value, 0.001);
        Assert.Equal(QuotaPaceState.Fine, projection.PaceState);
        Assert.Null(projection.CycleRunForecast);
    }

    [Fact]
    public void RecentSlopeProjectionCanWarn()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1_000);
        var reset = start.AddMinutes(10_080);
        var now = start.AddDays(2);
        var snapshot = Snapshot(55, reset);
        var samples = new[]
        {
            Sample(now.AddHours(-1), 45, reset),
            Sample(now, 55, reset)
        };

        var projection = QuotaProjectionEngine.Make(snapshot, samples, now);

        Assert.True(projection.ProjectedWeeklyUsedPercentAtReset > 100);
        Assert.Equal(QuotaPaceState.SlowDown, projection.PaceState);
    }

    [Fact]
    public void BurstAwareProjectionUsesObservedCadenceInsteadOfRecentClump()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1_000);
        var reset = start.AddDays(7);
        var now = start.AddDays(2);
        var snapshot = Snapshot(20, reset);
        var samples = new[]
        {
            Sample(start, 0, reset),
            Sample(start.AddHours(1), 0, reset),
            Sample(start.AddHours(1).AddMinutes(1), 10, reset),
            Sample(now.AddHours(-2), 10, reset),
            Sample(now.AddHours(-1), 10, reset),
            Sample(now.AddHours(-1).AddMinutes(1), 20, reset),
            Sample(now, 20, reset)
        };

        var projection = QuotaProjectionEngine.Make(snapshot, samples, now);

        Assert.Equal(70, projection.ProjectedWeeklyUsedPercentAtReset!.Value, 0.001);
        Assert.True(projection.CycleRunForecast?.HighProjectedWeeklyUsedPercentAtReset > 100);
        Assert.Equal(QuotaPaceState.SlowDown, projection.PaceState);
    }

    [Fact]
    public void CycleRunForecastRepeatsResetAlignedOvernightRuns()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1_000);
        var reset = start.AddDays(7);
        var now = start.AddDays(2).AddHours(12);
        var snapshot = Snapshot(10, reset);
        var samples = new[]
        {
            Sample(start.AddHours(18), 0, reset),
            Sample(start.AddHours(27), 5, reset),
            Sample(start.AddDays(1).AddHours(18), 5, reset),
            Sample(start.AddDays(1).AddHours(27), 10, reset),
            Sample(now, 10, reset)
        };

        var projection = QuotaProjectionEngine.Make(snapshot, samples, now);
        var forecast = projection.CycleRunForecast;

        Assert.NotNull(forecast);
        Assert.True(forecast.LowProjectedWeeklyUsedPercentAtReset > 70);
        Assert.True(forecast.HighProjectedWeeklyUsedPercentAtReset > forecast.LowProjectedWeeklyUsedPercentAtReset);
        Assert.NotEmpty(forecast.AverageRuns);
        Assert.NotEmpty(forecast.GhostRuns);
        Assert.All(forecast.ObservedIntensityRuns, run => Assert.True(run.StartDate < now && run.EndDate <= now));
        Assert.NotEmpty(forecast.LineSegments);
        Assert.Equal(now, forecast.LineSegments[0].StartDate);
        Assert.Equal(10, forecast.LineSegments[0].StartUsedPercent, 0.001);
        Assert.Equal(reset, forecast.LineSegments[^1].EndDate);
        Assert.Equal(forecast.ProjectedWeeklyUsedPercentAtReset, forecast.LineSegments[^1].EndUsedPercent, 0.001);
        Assert.Contains(forecast.LineSegments, segment => segment.Kind != QuotaForecastLineSegmentKind.ProjectedIdle);
        AssertForecastLineSegmentsAreConnected(forecast.LineSegments);
        Assert.Equal(now, forecast.CorridorPoints[0].Date);
        Assert.Equal(reset, forecast.CorridorPoints[^1].Date);
        Assert.All(forecast.CorridorPoints, point => Assert.True(point.LowerUsedPercent <= point.UpperUsedPercent));
    }

    [Fact]
    public void CycleRunForecastRequiresUsageIncreases()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1_000);
        var reset = start.AddMinutes(10_080);
        var now = start.AddDays(2);
        var snapshot = Snapshot(10, reset);
        var samples = new[]
        {
            Sample(start, 10, reset),
            Sample(now.AddHours(-1), 10, reset),
            Sample(now, 10, reset)
        };

        var projection = QuotaProjectionEngine.Make(snapshot, samples, now);

        Assert.Null(projection.CycleRunForecast);
    }

    private static RateLimitSnapshot Snapshot(double usedPercent, DateTimeOffset reset)
    {
        return new RateLimitSnapshot(
            "codex",
            null,
            new RateLimitWindow(5, 300, reset.AddHours(-1).ToUnixTimeSeconds()),
            new RateLimitWindow(usedPercent, 10_080, reset.ToUnixTimeSeconds()),
            null,
            "pro",
            null);
    }

    private static QuotaSample Sample(DateTimeOffset capturedAt, double usedPercent, DateTimeOffset reset)
    {
        return new QuotaSample(
            QuotaSample.Normalize(capturedAt),
            "codex",
            null,
            usedPercent,
            10_080,
            QuotaSample.Normalize(reset),
            5,
            300,
            QuotaSample.Normalize(capturedAt.AddHours(1)),
            "pro",
            null);
    }

    private static void AssertForecastLineSegmentsAreConnected(IReadOnlyList<QuotaForecastLineSegment> segments)
    {
        foreach (var pair in segments.Zip(segments.Skip(1)))
        {
            Assert.Equal(pair.First.EndDate, pair.Second.StartDate);
            Assert.Equal(pair.First.EndUsedPercent, pair.Second.StartUsedPercent, 0.001);
        }
    }
}
