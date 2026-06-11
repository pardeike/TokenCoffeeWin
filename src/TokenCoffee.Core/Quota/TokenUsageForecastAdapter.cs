namespace TokenCoffee.Core.Quota;

internal static class TokenUsageForecastAdapter
{
    public static QuotaCycleRunForecast? MakeCycleRunForecast(
        double current,
        DateTimeOffset startDate,
        DateTimeOffset resetDate,
        DateTimeOffset now,
        IReadOnlyList<QuotaSample> samples)
    {
        if (now >= resetDate || resetDate <= startDate)
        {
            return null;
        }

        var input = MakeForecastInput(current, startDate, resetDate, now, samples);
        if (input is null || !input.HasUsageIncreases)
        {
            return null;
        }

        UsageForecastResult result;
        try
        {
            result = new TokenUsageForecaster(ForecastParameters.Defaults).Forecast(input.Snapshot);
        }
        catch
        {
            return null;
        }

        var optimisticSegments = LineSegments(
            result.Optimistic,
            startDate,
            now,
            resetDate,
            result.CutoffMinutes);
        var pessimisticSegments = LineSegments(
            result.Pessimistic,
            startDate,
            now,
            resetDate,
            result.CutoffMinutes);
        if (optimisticSegments.Count == 0 || pessimisticSegments.Count == 0)
        {
            return null;
        }

        return new QuotaCycleRunForecast(
            result.Optimistic.FinalUsedPercent,
            result.Optimistic.FinalUsedPercent,
            result.Pessimistic.FinalUsedPercent,
            ForecastRuns(result.Pessimistic, startDate, resetDate),
            ForecastRuns(result.Optimistic, startDate, resetDate),
            optimisticSegments,
            optimisticSegments,
            pessimisticSegments,
            optimisticSegments,
            pessimisticSegments,
            CorridorPoints(result, startDate, now, resetDate),
            ObservedIntensityRuns(result.Sessions, startDate, now));
    }

    internal static TokenUsageForecastInput? MakeForecastInput(
        double current,
        DateTimeOffset startDate,
        DateTimeOffset resetDate,
        DateTimeOffset now,
        IReadOnlyList<QuotaSample> samples)
    {
        if (now >= resetDate || resetDate <= startDate)
        {
            return null;
        }

        var inputSamples = ForecastInputSamples(current, startDate, now, samples);
        if (inputSamples.Count == 0)
        {
            return null;
        }

        var snapshot = new UsageLimitSnapshot(
            inputSamples.LastOrDefault()?.LimitId,
            inputSamples.LastOrDefault()?.LimitName,
            inputSamples.LastOrDefault()?.PlanType,
            (resetDate - startDate).TotalMinutes,
            null,
            (now - startDate).TotalSeconds,
            current,
            null,
            null,
            null,
            inputSamples.Select(sample => new UsageSample(
                    null,
                    (sample.Date - startDate).TotalSeconds,
                    sample.UsedPercent))
                .ToArray());

        return new TokenUsageForecastInput(snapshot, inputSamples, HasUsageIncreases(inputSamples));
    }

    private static IReadOnlyList<ForecastInputSample> ForecastInputSamples(
        double current,
        DateTimeOffset startDate,
        DateTimeOffset now,
        IReadOnlyList<QuotaSample> samples)
    {
        var inputSamples = samples
            .Where(sample => sample.CapturedAt >= startDate && sample.CapturedAt <= now)
            .OrderBy(sample => sample.CapturedAt)
            .Select(sample => new ForecastInputSample(
                sample.CapturedAt,
                sample.WeeklyUsedPercent,
                sample.LimitId,
                sample.LimitName,
                sample.PlanType))
            .ToList();

        if (inputSamples.Count > 0 && Math.Abs((inputSamples[^1].Date - now).TotalSeconds) < 0.5)
        {
            inputSamples[^1] = inputSamples[^1] with { UsedPercent = current };
        }
        else
        {
            inputSamples.Add(new ForecastInputSample(
                now,
                current,
                inputSamples.LastOrDefault()?.LimitId,
                inputSamples.LastOrDefault()?.LimitName,
                inputSamples.LastOrDefault()?.PlanType));
        }

        return inputSamples;
    }

    private static bool HasUsageIncreases(IReadOnlyList<ForecastInputSample> samples)
    {
        if (samples.Count < 2)
        {
            return false;
        }

        for (var index = 1; index < samples.Count; index++)
        {
            if (samples[index].UsedPercent - samples[index - 1].UsedPercent > 0.0001)
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<QuotaForecastLineSegment> LineSegments(
        ScenarioForecast forecast,
        DateTimeOffset weeklyStartDate,
        DateTimeOffset now,
        DateTimeOffset resetDate,
        double cutoffMinutes)
    {
        if (forecast.Points.Count == 0)
        {
            return [];
        }

        var resetMinutes = (resetDate - weeklyStartDate).TotalMinutes;
        var nowMinutes = (now - weeklyStartDate).TotalMinutes;
        var offsets = ForecastLineOffsets(forecast, nowMinutes, resetMinutes);
        var segments = new List<QuotaForecastLineSegment>();
        for (var index = 1; index < offsets.Count; index++)
        {
            var startMinutes = offsets[index - 1];
            var endMinutes = offsets[index];
            if (endMinutes <= startMinutes)
            {
                continue;
            }

            var startPercent = TokenUsageForecaster.InterpolatedUsagePercent(forecast.Points, startMinutes)
                ?? forecast.Points.FirstOrDefault()?.UsedPercent
                ?? 0;
            var endPercent = TokenUsageForecaster.InterpolatedUsagePercent(forecast.Points, endMinutes)
                ?? startPercent;
            AppendLineSegment(
                new QuotaForecastLineSegment(
                    weeklyStartDate.AddMinutes(startMinutes),
                    weeklyStartDate.AddMinutes(endMinutes),
                    startPercent,
                    endPercent,
                    SegmentKind(startMinutes, endMinutes, forecast.Candidates, cutoffMinutes)),
                segments);
        }

        return segments;
    }

    private static IReadOnlyList<double> ForecastLineOffsets(
        ScenarioForecast forecast,
        double nowMinutes,
        double resetMinutes)
    {
        var offsets = new List<double> { nowMinutes, resetMinutes };
        offsets.AddRange(forecast.Points.Select(point => point.OffsetMinutes));
        foreach (var candidate in forecast.Candidates)
        {
            offsets.Add(candidate.StartMinutes);
            offsets.Add(candidate.StartMinutes + candidate.DurationMinutes);
        }

        return UniqueOffsets(offsets
            .Where(double.IsFinite)
            .Select(offset => Math.Min(resetMinutes, Math.Max(nowMinutes, offset))));
    }

    private static QuotaForecastLineSegmentKind SegmentKind(
        double startMinutes,
        double endMinutes,
        IReadOnlyList<FutureSessionCandidate> candidates,
        double cutoffMinutes)
    {
        var activeCandidates = candidates
            .Where(candidate =>
            {
                if (candidate.GainPercent <= 0.001)
                {
                    return false;
                }

                var candidateStart = Math.Max(candidate.StartMinutes, cutoffMinutes);
                var candidateEnd = candidate.StartMinutes + Math.Max(1, candidate.DurationMinutes);
                return candidateEnd > startMinutes + 0.001 && candidateStart < endMinutes - 0.001;
            })
            .ToArray();

        if (activeCandidates.Length == 0)
        {
            return QuotaForecastLineSegmentKind.ProjectedIdle;
        }

        return activeCandidates.Any(candidate => candidate.Source == CandidateSource.Continuation)
            ? QuotaForecastLineSegmentKind.CurrentProjectedActivity
            : QuotaForecastLineSegmentKind.ProjectedActivity;
    }

    private static IReadOnlyList<QuotaForecastRun> ForecastRuns(
        ScenarioForecast forecast,
        DateTimeOffset weeklyStartDate,
        DateTimeOffset resetDate)
    {
        return forecast.Candidates
            .Select(candidate =>
            {
                var startDate = weeklyStartDate.AddMinutes(candidate.StartMinutes);
                var endDate = Min(
                    resetDate,
                    weeklyStartDate.AddMinutes(candidate.StartMinutes + Math.Max(1, candidate.DurationMinutes)));
                if (endDate <= startDate)
                {
                    return null;
                }

                var startPercent = TokenUsageForecaster.InterpolatedUsagePercent(forecast.Points, candidate.StartMinutes)
                    ?? forecast.Points.FirstOrDefault()?.UsedPercent
                    ?? 0;
                var endOffset = (endDate - weeklyStartDate).TotalMinutes;
                var endPercent = TokenUsageForecaster.InterpolatedUsagePercent(forecast.Points, endOffset)
                    ?? startPercent;
                return new QuotaForecastRun(startDate, endDate, startPercent, endPercent);
            })
            .Where(run => run is not null)
            .Cast<QuotaForecastRun>()
            .ToArray();
    }

    private static IReadOnlyList<QuotaForecastCorridorPoint> CorridorPoints(
        UsageForecastResult result,
        DateTimeOffset weeklyStartDate,
        DateTimeOffset now,
        DateTimeOffset resetDate)
    {
        var nowMinutes = (now - weeklyStartDate).TotalMinutes;
        var resetMinutes = (resetDate - weeklyStartDate).TotalMinutes;
        var offsets = UniqueOffsets(
            new[] { nowMinutes, resetMinutes }
                .Concat(result.Optimistic.Points.Select(point => point.OffsetMinutes))
                .Concat(result.Pessimistic.Points.Select(point => point.OffsetMinutes))
                .Select(offset => Math.Min(resetMinutes, Math.Max(nowMinutes, offset))));

        return offsets.Select(offset =>
        {
            var low = TokenUsageForecaster.InterpolatedUsagePercent(result.Optimistic.Points, offset)
                ?? result.CurrentUsedPercent;
            var high = TokenUsageForecaster.InterpolatedUsagePercent(result.Pessimistic.Points, offset)
                ?? low;
            return new QuotaForecastCorridorPoint(
                weeklyStartDate.AddMinutes(offset),
                (low + high) / 2,
                Math.Min(low, high),
                Math.Max(low, high));
        }).ToArray();
    }

    private static IReadOnlyList<QuotaForecastRun> ObservedIntensityRuns(
        IReadOnlyList<UsageSession> sessions,
        DateTimeOffset weeklyStartDate,
        DateTimeOffset now)
    {
        return sessions
            .Where(session => session.IsIntense)
            .Select(session =>
            {
                var startDate = weeklyStartDate.AddMinutes(session.StartMinutes);
                var endMinutes = Math.Max(session.EndMinutes, session.StartMinutes + session.DurationMinutes);
                var endDate = Min(now, weeklyStartDate.AddMinutes(endMinutes));
                if (endDate <= startDate)
                {
                    return null;
                }

                var firstEvent = session.Events.FirstOrDefault();
                var lastEvent = session.Events.LastOrDefault();
                return new QuotaForecastRun(
                    startDate,
                    endDate,
                    firstEvent is null ? 0 : firstEvent.UsedPercent - firstEvent.DeltaPercent,
                    lastEvent?.UsedPercent ?? firstEvent?.UsedPercent ?? 0);
            })
            .Where(run => run is not null)
            .Cast<QuotaForecastRun>()
            .ToArray();
    }

    private static void AppendLineSegment(
        QuotaForecastLineSegment segment,
        List<QuotaForecastLineSegment> segments)
    {
        if (segment.EndDate <= segment.StartDate)
        {
            return;
        }

        if (segments.LastOrDefault() is { } last
            && last.Kind == segment.Kind
            && Math.Abs((last.EndDate - segment.StartDate).TotalSeconds) < 0.5
            && Math.Abs(last.EndUsedPercent - segment.StartUsedPercent) < 0.001)
        {
            segments[^1] = last with
            {
                EndDate = segment.EndDate,
                EndUsedPercent = segment.EndUsedPercent
            };
            return;
        }

        segments.Add(segment);
    }

    private static IReadOnlyList<double> UniqueOffsets(IEnumerable<double> offsets)
    {
        var unique = new List<double>();
        foreach (var offset in offsets.Order())
        {
            if (unique.LastOrDefault(double.NegativeInfinity) is { } last && Math.Abs(offset - last) < 1.0 / 120.0)
            {
                continue;
            }

            unique.Add(offset);
        }

        return unique;
    }

    private static DateTimeOffset Min(DateTimeOffset lhs, DateTimeOffset rhs) => lhs <= rhs ? lhs : rhs;
}

internal sealed record TokenUsageForecastInput(
    UsageLimitSnapshot Snapshot,
    IReadOnlyList<ForecastInputSample> InputSamples,
    bool HasUsageIncreases);

internal sealed record ForecastInputSample(
    DateTimeOffset Date,
    double UsedPercent,
    string? LimitId,
    string? LimitName,
    string? PlanType);
