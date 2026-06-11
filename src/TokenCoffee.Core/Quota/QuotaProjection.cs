using TokenCoffee.Core.Codex;

namespace TokenCoffee.Core.Quota;

public enum QuotaPaceState
{
    NoData,
    Fine,
    Watch,
    SlowDown
}

public sealed record QuotaProjection(
    double CurrentWeeklyUsedPercent,
    double? IdealWeeklyUsedPercent,
    double? ProjectedWeeklyUsedPercentAtReset,
    double? LowProjectedWeeklyUsedPercentAtReset,
    double? HighProjectedWeeklyUsedPercentAtReset,
    DateTimeOffset? WeeklyResetDate,
    DateTimeOffset? WeeklyWindowStartDate,
    QuotaPaceState PaceState);

public static class QuotaProjectionEngine
{
    public static QuotaProjection Make(
        RateLimitSnapshot? snapshot,
        IReadOnlyList<QuotaSample> samples,
        DateTimeOffset? now = null)
    {
        if (snapshot?.Secondary is null)
        {
            return new QuotaProjection(0, null, null, null, null, null, null, QuotaPaceState.NoData);
        }

        var current = snapshot.Secondary.UsedPercent;
        var resetDate = snapshot.Secondary.ResetDate;
        var durationMinutes = snapshot.Secondary.WindowDurationMins;
        if (resetDate is null || durationMinutes is null || durationMinutes <= 0)
        {
            return new QuotaProjection(current, null, null, null, null, resetDate, null, QuotaPaceState.Watch);
        }

        var referenceDate = now ?? DateTimeOffset.Now;
        var duration = TimeSpan.FromMinutes(durationMinutes.Value);
        var startDate = resetDate.Value.Subtract(duration);
        var elapsed = Clamp(referenceDate - startDate, TimeSpan.Zero, duration);
        var remaining = resetDate.Value > referenceDate ? resetDate.Value - referenceDate : TimeSpan.Zero;
        var elapsedFraction = duration.TotalSeconds <= 0 ? 0 : elapsed.TotalSeconds / duration.TotalSeconds;
        var ideal = elapsedFraction * 100;

        var projected = elapsedFraction > 0.001 ? current / elapsedFraction : current;
        var low = Math.Max(current, projected);
        var high = HighProjection(current, projected, samples, remaining);
        var paceProjected = high;

        var state = paceProjected >= 100 || current >= 100
            ? QuotaPaceState.SlowDown
            : paceProjected >= 90 || current >= ideal + 5
                ? QuotaPaceState.Watch
                : QuotaPaceState.Fine;

        return new QuotaProjection(
            current,
            ideal,
            projected,
            low,
            high,
            resetDate,
            startDate,
            state);
    }

    private static double HighProjection(
        double current,
        double projected,
        IReadOnlyList<QuotaSample> samples,
        TimeSpan remaining)
    {
        if (samples.Count < 2 || remaining <= TimeSpan.Zero)
        {
            return projected;
        }

        var recent = samples
            .OrderBy(sample => sample.CapturedAt)
            .TakeLast(Math.Min(24, samples.Count))
            .ToArray();
        var first = recent.First();
        var last = recent.Last();
        var hours = Math.Max(0.1, (last.CapturedAt - first.CapturedAt).TotalHours);
        var slopePerHour = Math.Max(0, (last.WeeklyUsedPercent - first.WeeklyUsedPercent) / hours);
        var burstProjection = current + slopePerHour * remaining.TotalHours * 0.25;

        if (current >= 70)
        {
            burstProjection = Math.Max(burstProjection, current * 2 + 1);
        }

        return Math.Max(projected, burstProjection);
    }

    private static TimeSpan Clamp(TimeSpan value, TimeSpan minimum, TimeSpan maximum)
    {
        if (value < minimum)
        {
            return minimum;
        }

        return value > maximum ? maximum : value;
    }
}
