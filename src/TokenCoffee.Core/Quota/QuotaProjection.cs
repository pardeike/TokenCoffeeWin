using TokenCoffee.Core.Codex;

namespace TokenCoffee.Core.Quota;

public enum QuotaPaceState
{
    NoData,
    Fine,
    Watch,
    SlowDown
}

public sealed record QuotaCycleRunForecast(
    double ProjectedWeeklyUsedPercentAtReset,
    double LowProjectedWeeklyUsedPercentAtReset,
    double HighProjectedWeeklyUsedPercentAtReset,
    IReadOnlyList<QuotaForecastRun> GhostRuns,
    IReadOnlyList<QuotaForecastRun> AverageRuns,
    IReadOnlyList<QuotaForecastLineSegment> LineSegments,
    IReadOnlyList<QuotaForecastLineSegment> LowLineSegments,
    IReadOnlyList<QuotaForecastLineSegment> HighLineSegments,
    IReadOnlyList<QuotaForecastLineSegment> EarliestLineSegments,
    IReadOnlyList<QuotaForecastLineSegment> LatestLineSegments,
    IReadOnlyList<QuotaForecastCorridorPoint> CorridorPoints,
    IReadOnlyList<QuotaForecastRun> ObservedIntensityRuns);

public enum QuotaForecastLineSegmentKind
{
    ProjectedIdle,
    ProjectedActivity,
    CurrentProjectedActivity
}

public sealed record QuotaForecastLineSegment(
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    double StartUsedPercent,
    double EndUsedPercent,
    QuotaForecastLineSegmentKind Kind);

public sealed record QuotaForecastRun(
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    double StartUsedPercent,
    double EndUsedPercent);

public sealed record QuotaForecastCorridorPoint(
    DateTimeOffset Date,
    double AverageUsedPercent,
    double LowerUsedPercent,
    double UpperUsedPercent);

public sealed record QuotaProjection(
    double CurrentWeeklyUsedPercent,
    double? IdealWeeklyUsedPercent,
    double? ProjectedWeeklyUsedPercentAtReset,
    double? LowProjectedWeeklyUsedPercentAtReset,
    double? HighProjectedWeeklyUsedPercentAtReset,
    QuotaCycleRunForecast? CycleRunForecast,
    DateTimeOffset? WeeklyResetDate,
    DateTimeOffset? WeeklyWindowStartDate,
    QuotaPaceState PaceState);

public static class QuotaProjectionEngine
{
    private const double MinimumUsageDelta = 0.05;
    private static readonly TimeSpan MinimumBurstHistory = TimeSpan.FromHours(6);
    private static readonly TimeSpan BurstMergeGap = TimeSpan.FromMinutes(90);
    private static readonly TimeSpan ActiveBurstGrace = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MinimumExpectedBurst = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MaximumBurstContinuation = TimeSpan.FromMinutes(30);

    public static QuotaProjection Make(
        RateLimitSnapshot? snapshot,
        IReadOnlyList<QuotaSample> samples,
        DateTimeOffset? now = null)
    {
        if (snapshot?.Secondary is null)
        {
            return new QuotaProjection(0, null, null, null, null, null, null, null, QuotaPaceState.NoData);
        }

        var current = snapshot.Secondary.UsedPercent;
        var resetDate = snapshot.Secondary.ResetDate;
        var durationMinutes = snapshot.Secondary.WindowDurationMins;
        if (resetDate is null || durationMinutes is null || durationMinutes <= 0)
        {
            return new QuotaProjection(current, null, null, null, null, null, resetDate, null, QuotaPaceState.Watch);
        }

        var referenceDate = now ?? DateTimeOffset.Now;
        var duration = TimeSpan.FromMinutes(durationMinutes.Value);
        var startDate = resetDate.Value.Subtract(duration);
        var elapsed = Clamp(referenceDate - startDate, TimeSpan.Zero, duration);
        var remaining = resetDate.Value > referenceDate ? resetDate.Value - referenceDate : TimeSpan.Zero;
        var elapsedFraction = duration.TotalSeconds <= 0 ? 0 : elapsed.TotalSeconds / duration.TotalSeconds;
        var ideal = elapsedFraction * 100;
        var currentWindowSamples = CurrentWindowSamples(snapshot, startDate, resetDate.Value, referenceDate, samples);

        var projected = ProjectedUsage(current, remaining, elapsedFraction, referenceDate, currentWindowSamples);
        var cycleForecast = TokenUsageForecastAdapter.MakeCycleRunForecast(
            current,
            startDate,
            resetDate.Value,
            referenceDate,
            currentWindowSamples);
        var low = cycleForecast?.LowProjectedWeeklyUsedPercentAtReset ?? projected;
        var high = cycleForecast?.HighProjectedWeeklyUsedPercentAtReset ?? projected;
        var paceProjected = cycleForecast?.HighProjectedWeeklyUsedPercentAtReset
            ?? cycleForecast?.ProjectedWeeklyUsedPercentAtReset
            ?? projected;

        return new QuotaProjection(
            current,
            ideal,
            projected,
            low,
            high,
            cycleForecast,
            resetDate,
            startDate,
            PaceState(current, paceProjected));
    }

    internal static IReadOnlyList<QuotaSample> CurrentWindowSamples(
        RateLimitSnapshot snapshot,
        DateTimeOffset startDate,
        DateTimeOffset resetDate,
        DateTimeOffset now,
        IReadOnlyList<QuotaSample> samples)
    {
        var limitId = snapshot.LimitId ?? "codex";
        return samples
            .Where(sample =>
                sample.LimitId == limitId
                && sample.CapturedAt >= startDate
                && sample.CapturedAt <= now
                && SameReset(sample.WeeklyResetsAt, resetDate))
            .OrderBy(sample => sample.CapturedAt)
            .ToArray();
    }

    private static double ProjectedUsage(
        double current,
        TimeSpan remaining,
        double elapsedFraction,
        DateTimeOffset now,
        IReadOnlyList<QuotaSample> samples)
    {
        var fallbackProjection = elapsedFraction > 0.001 ? current / elapsedFraction : current;
        if (BurstAwareProjection(current, remaining, now, samples) is { } burstAwareProjection)
        {
            return burstAwareProjection;
        }

        var recentCutoff = now.Subtract(TimeSpan.FromHours(12));
        var recentSamples = samples.Where(sample => sample.CapturedAt >= recentCutoff).ToArray();
        var slopeSamples = recentSamples.Length >= 2 ? recentSamples : samples;
        var first = slopeSamples.FirstOrDefault();
        var last = slopeSamples.LastOrDefault();
        if (first is not null && last is not null && last.CapturedAt > first.CapturedAt)
        {
            var deltaPercent = last.WeeklyUsedPercent - first.WeeklyUsedPercent;
            var deltaSeconds = (last.CapturedAt - first.CapturedAt).TotalSeconds;
            var slope = Math.Max(0, deltaPercent / Math.Max(1, deltaSeconds));
            return current + slope * remaining.TotalSeconds;
        }

        return fallbackProjection;
    }

    private static double? BurstAwareProjection(
        double current,
        TimeSpan remaining,
        DateTimeOffset now,
        IReadOnlyList<QuotaSample> samples)
    {
        if (samples.Count < 3 || samples.FirstOrDefault() is not { } firstSample)
        {
            return null;
        }

        var observedEnd = Max(now, samples.LastOrDefault()?.CapturedAt ?? now);
        var observedDuration = observedEnd - firstSample.CapturedAt;
        if (observedDuration < MinimumBurstHistory)
        {
            return null;
        }

        var bursts = UsageBursts(samples);
        if (bursts.Count == 0)
        {
            return current;
        }

        var gainPerBurst = RobustAverage(bursts.Select(burst => burst.UsedPercentGain));
        var burstsPerSecond = bursts.Count / observedDuration.TotalSeconds;
        var cadenceGain = gainPerBurst * burstsPerSecond * remaining.TotalSeconds;
        var continuationGain = CurrentBurstContinuationGain(bursts, gainPerBurst, now, remaining);
        return Math.Max(current, current + cadenceGain + continuationGain);
    }

    private static IReadOnlyList<UsageBurst> UsageBursts(IReadOnlyList<QuotaSample> samples)
    {
        var bursts = new List<UsageBurst>();
        for (var index = 1; index < samples.Count; index++)
        {
            var previous = samples[index - 1];
            var current = samples[index];
            var delta = current.WeeklyUsedPercent - previous.WeeklyUsedPercent;
            if (delta < MinimumUsageDelta || current.CapturedAt <= previous.CapturedAt)
            {
                continue;
            }

            var interval = new UsageInterval(previous.CapturedAt, current.CapturedAt, delta);
            if (bursts.Count > 0 && interval.StartDate - bursts[^1].EndDate <= BurstMergeGap)
            {
                bursts[^1].Append(interval);
            }
            else
            {
                bursts.Add(new UsageBurst(interval));
            }
        }

        return bursts;
    }

    private static double CurrentBurstContinuationGain(
        IReadOnlyList<UsageBurst> bursts,
        double typicalGain,
        DateTimeOffset now,
        TimeSpan remaining)
    {
        var lastBurst = bursts[^1];
        if (now - lastBurst.EndDate > ActiveBurstGrace)
        {
            return 0;
        }

        var typicalDuration = Max(
            MinimumExpectedBurst,
            TimeSpan.FromSeconds(RobustAverage(bursts.Select(burst => burst.ActiveDuration.TotalSeconds))));
        var expectedContinuation = Min(
            MaximumBurstContinuation,
            Max(TimeSpan.Zero, typicalDuration - lastBurst.ActiveDuration),
            remaining);
        if (expectedContinuation <= TimeSpan.Zero)
        {
            return 0;
        }

        var burstRate = lastBurst.UsedPercentGain / Math.Max(1, lastBurst.ActiveDuration.TotalSeconds);
        var gain = Math.Min(typicalGain, burstRate * expectedContinuation.TotalSeconds);
        return gain >= MinimumUsageDelta ? gain : 0;
    }

    private static double RobustAverage(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0)
        {
            return 0;
        }

        var mean = sorted.Sum() / sorted.Length;
        if (sorted.Length < 3)
        {
            return mean;
        }

        var middle = sorted.Length / 2;
        var median = sorted.Length % 2 == 0
            ? (sorted[middle - 1] + sorted[middle]) / 2
            : sorted[middle];
        return (mean + median) / 2;
    }

    private static QuotaPaceState PaceState(double current, double projected)
    {
        if (projected >= 100 || current >= 100)
        {
            return QuotaPaceState.SlowDown;
        }

        return projected >= 90 ? QuotaPaceState.Watch : QuotaPaceState.Fine;
    }

    private static bool SameReset(DateTimeOffset? sampleReset, DateTimeOffset resetDate) =>
        sampleReset is not null && Math.Abs((sampleReset.Value - resetDate).TotalSeconds) < 5;

    private static TimeSpan Clamp(TimeSpan value, TimeSpan minimum, TimeSpan maximum)
    {
        if (value < minimum)
        {
            return minimum;
        }

        return value > maximum ? maximum : value;
    }

    private static DateTimeOffset Max(DateTimeOffset lhs, DateTimeOffset rhs) => lhs >= rhs ? lhs : rhs;

    private static TimeSpan Max(TimeSpan lhs, TimeSpan rhs) => lhs >= rhs ? lhs : rhs;

    private static TimeSpan Min(params TimeSpan[] values) => values.Min();

    private sealed record UsageInterval(DateTimeOffset StartDate, DateTimeOffset EndDate, double UsedPercentGain)
    {
        public TimeSpan Duration => TimeSpan.FromSeconds(Math.Max(1, (EndDate - StartDate).TotalSeconds));
    }

    private sealed class UsageBurst
    {
        public UsageBurst(UsageInterval interval)
        {
            StartDate = interval.StartDate;
            EndDate = interval.EndDate;
            UsedPercentGain = interval.UsedPercentGain;
            ActiveDuration = interval.Duration;
        }

        public DateTimeOffset StartDate { get; private set; }

        public DateTimeOffset EndDate { get; private set; }

        public double UsedPercentGain { get; private set; }

        public TimeSpan ActiveDuration { get; private set; }

        public void Append(UsageInterval interval)
        {
            EndDate = interval.EndDate;
            UsedPercentGain += interval.UsedPercentGain;
            ActiveDuration += interval.Duration;
        }
    }
}
