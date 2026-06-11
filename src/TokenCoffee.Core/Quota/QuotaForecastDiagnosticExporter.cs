using System.Text.Json;
using System.Text.Json.Serialization;
using TokenCoffee.Core.Codex;

namespace TokenCoffee.Core.Quota;

public static class QuotaForecastDiagnosticExporter
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static byte[] MakeDiagnosticsData(
        RateLimitSnapshot? snapshot,
        IReadOnlyList<QuotaSample> samples,
        DateTimeOffset now,
        string syncStatusDescription = "local",
        DateTimeOffset? generatedAt = null)
    {
        var projection = QuotaProjectionEngine.Make(snapshot, samples, now);
        var currentWindowSamples = CurrentWindowSamples(snapshot, samples, now);
        var inputSamples = CurrentInputSamples(snapshot, currentWindowSamples, now);
        var root = new
        {
            generatedAt = generatedAt ?? DateTimeOffset.Now,
            now,
            syncStatus = syncStatusDescription,
            projection = new
            {
                projection.CurrentWeeklyUsedPercent,
                projection.IdealWeeklyUsedPercent,
                projection.ProjectedWeeklyUsedPercentAtReset,
                projection.LowProjectedWeeklyUsedPercentAtReset,
                projection.HighProjectedWeeklyUsedPercentAtReset,
                projection.WeeklyResetDate,
                projection.WeeklyWindowStartDate,
                projection.PaceState,
                cycleRunForecast = ForecastSummary(projection.CycleRunForecast)
            },
            samples = new
            {
                storedSampleCount = samples.Count,
                currentWindowSampleCount = currentWindowSamples.Count,
                inputSampleCount = inputSamples.Count,
                firstInputOffsetSeconds = OffsetSeconds(inputSamples.FirstOrDefault()?.CapturedAt, projection.WeeklyWindowStartDate),
                lastInputOffsetSeconds = OffsetSeconds(inputSamples.LastOrDefault()?.CapturedAt, projection.WeeklyWindowStartDate)
            },
            snapshot,
            inputSamples = inputSamples.Select(sample => new
            {
                sample.CapturedAt,
                offsetSeconds = OffsetSeconds(sample.CapturedAt, projection.WeeklyWindowStartDate),
                sample.LimitId,
                sample.WeeklyUsedPercent,
                sample.FiveHourUsedPercent,
                sample.WeeklyResetsAt,
                sample.FiveHourResetsAt
            })
        };

        return JsonSerializer.SerializeToUtf8Bytes(root, SerializerOptions);
    }

    private static IReadOnlyList<QuotaSample> CurrentWindowSamples(
        RateLimitSnapshot? snapshot,
        IReadOnlyList<QuotaSample> samples,
        DateTimeOffset now)
    {
        if (snapshot?.Secondary?.ResetDate is null || snapshot.Secondary.WindowDurationMins is null)
        {
            return [];
        }

        var limitId = snapshot.LimitId ?? "codex";
        var resetDate = snapshot.Secondary.ResetDate.Value;
        var startDate = resetDate.AddMinutes(-snapshot.Secondary.WindowDurationMins.Value);
        return samples
            .Where(sample =>
                sample.LimitId == limitId
                && sample.CapturedAt >= startDate
                && sample.CapturedAt <= now
                && SameReset(sample.WeeklyResetsAt, resetDate))
            .OrderBy(sample => sample.CapturedAt)
            .ToArray();
    }

    private static object? ForecastSummary(QuotaCycleRunForecast? forecast)
    {
        if (forecast is null)
        {
            return null;
        }

        return new
        {
            forecast.ProjectedWeeklyUsedPercentAtReset,
            forecast.LowProjectedWeeklyUsedPercentAtReset,
            forecast.HighProjectedWeeklyUsedPercentAtReset,
            ghostRunCount = forecast.GhostRuns.Count,
            averageRunCount = forecast.AverageRuns.Count,
            lineSegmentCount = forecast.LineSegments.Count,
            lowLineSegmentCount = forecast.LowLineSegments.Count,
            highLineSegmentCount = forecast.HighLineSegments.Count,
            corridorPointCount = forecast.CorridorPoints.Count,
            observedIntensityRunCount = forecast.ObservedIntensityRuns.Count,
            firstLineSegment = SegmentSummary(forecast.LineSegments.FirstOrDefault()),
            lastLineSegment = SegmentSummary(forecast.LineSegments.LastOrDefault())
        };
    }

    private static object? SegmentSummary(QuotaForecastLineSegment? segment)
    {
        if (segment is null)
        {
            return null;
        }

        return new
        {
            segment.StartDate,
            segment.EndDate,
            segment.StartUsedPercent,
            segment.EndUsedPercent,
            segment.Kind
        };
    }

    private static IReadOnlyList<QuotaSample> CurrentInputSamples(
        RateLimitSnapshot? snapshot,
        IReadOnlyList<QuotaSample> currentWindowSamples,
        DateTimeOffset now)
    {
        var samples = currentWindowSamples;
        if (snapshot is not null && QuotaSample.FromSnapshot(snapshot, now) is { } current)
        {
            samples = QuotaSampleStore.MergeSamples(
                currentWindowSamples.Concat([current]),
                QuotaSampleRetentionPolicy.CountOnly(currentWindowSamples.Count + 1),
                now);
        }

        return samples;
    }

    private static double? OffsetSeconds(DateTimeOffset? date, DateTimeOffset? startDate) =>
        date is null || startDate is null ? null : (date.Value - startDate.Value).TotalSeconds;

    private static bool SameReset(DateTimeOffset? first, DateTimeOffset second) =>
        first is not null && QuotaSample.SyncTimestamp(first) == QuotaSample.SyncTimestamp(second);
}
