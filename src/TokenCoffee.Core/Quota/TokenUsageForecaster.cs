namespace TokenCoffee.Core.Quota;

internal sealed class TokenUsageForecaster(ForecastParameters? parameters = null)
{
    private readonly ForecastParameters parameters = parameters ?? ForecastParameters.Defaults;

    public UsageForecastResult Forecast(UsageLimitSnapshot snapshot)
    {
        var data = Normalize(snapshot);
        if (data.Samples.Count == 0)
        {
            throw new InvalidOperationException("No usable samples were found in the quota snapshot.");
        }

        var endMinutes = data.WeeklyWindowMinutes;
        var requestedCutoff = this.parameters.CutoffMinutes ?? data.ElapsedWindowMinutes;
        var firstOffset = data.Samples[0].OffsetMinutes;
        var cutoff = Clamp(requestedCutoff, firstOffset, Math.Min(data.ElapsedWindowMinutes, endMinutes));
        var trainSamples = SamplesUpTo(cutoff, data.Samples);
        var current = ValueAt(cutoff, data.Samples, data.WeeklyUsedPercent);
        var events = ChangeEvents(trainSamples);
        var sessions = DetectSessions(events, this.parameters);
        var slopes = MakeSlopeStats(trainSamples, cutoff, current, this.parameters, endMinutes);

        var optimisticMode = new ForecastMode(
            ForecastScenarioName.Optimistic,
            0.38,
            0.62,
            1.16,
            0.22,
            0.72,
            0.30,
            0.42,
            this.parameters.OptimisticActivityScale,
            0.86);
        var pessimisticMode = new ForecastMode(
            ForecastScenarioName.Pessimistic,
            0.78,
            0.40,
            0.84,
            0.58,
            1.16,
            1.05,
            0.22,
            this.parameters.PessimisticActivityScale,
            1.16);

        var optimistic = MakeForecast(sessions, events, cutoff, endMinutes, current, this.parameters, slopes, optimisticMode);
        var pessimistic = MakeForecast(sessions, events, cutoff, endMinutes, current, this.parameters, slopes, pessimisticMode);
        var linear = MakeLinearReference(cutoff, endMinutes, current, this.parameters, slopes);
        var heldout = this.parameters.IncludeHeldoutSamples
            ? data.Samples
                .Where(sample => sample.OffsetMinutes >= cutoff && sample.OffsetMinutes <= data.ElapsedWindowMinutes)
                .Select(sample => new ForecastPoint(sample.OffsetMinutes, sample.UsedPercent))
                .ToList()
            : [];

        if (heldout.Count > 0 && heldout[0].OffsetMinutes > cutoff)
        {
            heldout.Insert(0, new ForecastPoint(cutoff, current));
        }

        return new UsageForecastResult(
            this.parameters,
            cutoff,
            endMinutes,
            current,
            linear,
            linear.LastOrDefault()?.UsedPercent ?? current,
            FirstCrossing(linear),
            optimistic,
            pessimistic,
            heldout,
            events,
            sessions,
            slopes);
    }

    internal static double? FirstCrossing(IReadOnlyList<ForecastPoint> points, double threshold = 100)
    {
        if (points.Count < 2)
        {
            return null;
        }

        for (var index = 1; index < points.Count; index++)
        {
            var previous = points[index - 1];
            var current = points[index];
            if (previous.UsedPercent < threshold && current.UsedPercent >= threshold)
            {
                var fraction = (threshold - previous.UsedPercent) /
                    Math.Max(1e-9, current.UsedPercent - previous.UsedPercent);
                return previous.OffsetMinutes + (current.OffsetMinutes - previous.OffsetMinutes) * fraction;
            }
        }

        return null;
    }

    internal static double? InterpolatedUsagePercent(IReadOnlyList<ForecastPoint> points, double offsetMinutes)
    {
        if (points.Count == 0)
        {
            return null;
        }

        if (offsetMinutes <= points[0].OffsetMinutes)
        {
            return points[0].UsedPercent;
        }

        for (var index = 1; index < points.Count; index++)
        {
            var previous = points[index - 1];
            var current = points[index];
            if (offsetMinutes <= current.OffsetMinutes)
            {
                var fraction = Clamp(
                    (offsetMinutes - previous.OffsetMinutes) /
                    Math.Max(1e-9, current.OffsetMinutes - previous.OffsetMinutes),
                    0,
                    1);
                return previous.UsedPercent + (current.UsedPercent - previous.UsedPercent) * fraction;
            }
        }

        return points[^1].UsedPercent;
    }

    private static NormalizedSnapshot Normalize(UsageLimitSnapshot raw)
    {
        var normalizedSamples = raw.Samples
            .Select(sample =>
            {
                double offsetMinutes;
                if (sample.OffsetMinutes is { } minutes && double.IsFinite(minutes))
                {
                    offsetMinutes = minutes;
                }
                else if (sample.OffsetSeconds is { } seconds && double.IsFinite(seconds))
                {
                    offsetMinutes = seconds / 60;
                }
                else
                {
                    return null;
                }

                var offsetSeconds = sample.OffsetSeconds is { } explicitSeconds && double.IsFinite(explicitSeconds)
                    ? explicitSeconds
                    : offsetMinutes * 60;
                var used = sample.WeeklyUsedPercent;
                return double.IsFinite(offsetMinutes) && double.IsFinite(used)
                    ? new NormalizedSample(offsetMinutes, offsetSeconds, used)
                    : null;
            })
            .Where(sample => sample is not null)
            .Cast<NormalizedSample>()
            .OrderBy(sample => sample.OffsetMinutes)
            .ThenBy(sample => sample.UsedPercent)
            .ToArray();

        var weeklyWindow = raw.WeeklyWindowMinutes ?? 10_080;
        var elapsed = raw.ElapsedWindowMinutes
            ?? raw.ElapsedWindowSeconds / 60
            ?? normalizedSamples.LastOrDefault()?.OffsetMinutes
            ?? 0;
        var weeklyUsed = raw.WeeklyUsedPercent ?? normalizedSamples.LastOrDefault()?.UsedPercent ?? 0;
        return new NormalizedSnapshot(weeklyWindow, elapsed, weeklyUsed, normalizedSamples);
    }

    private static double ValueAt(
        double offsetMinutes,
        IReadOnlyList<NormalizedSample> samples,
        double fallback = 0)
    {
        if (samples.Count == 0)
        {
            return fallback;
        }

        var low = 0;
        var high = samples.Count - 1;
        var answer = -1;
        while (low <= high)
        {
            var middle = (low + high) >> 1;
            if (samples[middle].OffsetMinutes <= offsetMinutes)
            {
                answer = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return answer < 0 ? samples[0].UsedPercent : samples[answer].UsedPercent;
    }

    private static IReadOnlyList<NormalizedSample> SamplesUpTo(
        double cutoff,
        IReadOnlyList<NormalizedSample> samples)
    {
        var output = samples.Where(sample => sample.OffsetMinutes <= cutoff).ToList();
        var used = ValueAt(cutoff, samples, samples.FirstOrDefault()?.UsedPercent ?? 0);
        if (output.Count == 0 || output[^1].OffsetMinutes < cutoff)
        {
            output.Add(new NormalizedSample(cutoff, cutoff * 60, used));
        }

        return output;
    }

    private static IReadOnlyList<UsageChangeEvent> ChangeEvents(IReadOnlyList<NormalizedSample> samples)
    {
        if (samples.Count < 2)
        {
            return [];
        }

        var events = new List<UsageChangeEvent>();
        var lastUsed = samples[0].UsedPercent;
        foreach (var point in samples.Skip(1))
        {
            var delta = point.UsedPercent - lastUsed;
            if (delta > 1e-9)
            {
                events.Add(new UsageChangeEvent(point.OffsetMinutes, point.UsedPercent, delta));
            }

            lastUsed = point.UsedPercent;
        }

        return events;
    }

    private static UsageSession FinalizeSession(
        double start,
        double end,
        double gain,
        IReadOnlyList<UsageChangeEvent> events,
        ForecastParameters parameters)
    {
        var rawSpan = Math.Max(0, end - start);
        var minimumDuration = Math.Max(20, Math.Min(180, parameters.MaxIdleGapInsideSessionMinutes * 0.6));
        var duration = Math.Max(rawSpan, minimumDuration);
        var intensity = gain / Math.Max(duration, 1) * 60;
        var intense = intensity >= parameters.BurstThresholdPercentPerHour ||
            gain >= parameters.MinimumGainForIntenseClusterPercent;

        var cumulative = 0.0;
        var profile = new List<SessionProfilePoint> { new(0, 0) };
        foreach (var item in events)
        {
            cumulative += item.DeltaPercent;
            var rawRelative = item.OffsetMinutes - start;
            var relative = rawSpan > 0 ? Clamp(rawRelative, 0, duration) : Math.Max(3, duration * 0.35);
            profile.Add(new SessionProfilePoint(relative, Clamp(cumulative / gain, 0, 1)));
        }

        if ((profile.LastOrDefault()?.RelativeMinutes ?? 0) < duration)
        {
            profile.Add(new SessionProfilePoint(duration, 1));
        }

        return new UsageSession(start, end, rawSpan, duration, gain, intensity, intense, events, profile);
    }

    private static IReadOnlyList<UsageSession> DetectSessions(
        IReadOnlyList<UsageChangeEvent> events,
        ForecastParameters parameters)
    {
        var sessions = new List<UsageSession>();
        double? start = null;
        var end = 0.0;
        var lastOffset = 0.0;
        var gain = 0.0;
        var currentEvents = new List<UsageChangeEvent>();

        UsageSession? CloseCurrent() => start is null
            ? null
            : FinalizeSession(start.Value, end, gain, currentEvents, parameters);

        foreach (var item in events)
        {
            if (start is null || item.OffsetMinutes - lastOffset > parameters.MaxIdleGapInsideSessionMinutes)
            {
                if (CloseCurrent() is { } closed)
                {
                    sessions.Add(closed);
                }

                start = item.OffsetMinutes;
                end = item.OffsetMinutes;
                lastOffset = item.OffsetMinutes;
                gain = item.DeltaPercent;
                currentEvents = [item];
            }
            else
            {
                end = item.OffsetMinutes;
                lastOffset = item.OffsetMinutes;
                gain += item.DeltaPercent;
                currentEvents.Add(item);
            }
        }

        if (CloseCurrent() is { } final)
        {
            sessions.Add(final);
        }

        return sessions;
    }

    private static double RecencyWeight(double time, double cutoff, double halfLifeMinutes) =>
        Math.Exp(-Math.Max(0, cutoff - time) / Math.Max(1, halfLifeMinutes) * Math.Log(2.0));

    private static double WeightedQuantile(IEnumerable<(double Value, double Weight)> items, double quantile)
    {
        var ordered = items
            .Select(item => (item.Value, Weight: Math.Max(0, item.Weight)))
            .Where(item => double.IsFinite(item.Value) && double.IsFinite(item.Weight) && item.Weight > 0)
            .OrderBy(item => item.Value)
            .ToArray();
        if (ordered.Length == 0)
        {
            return 0;
        }

        var total = ordered.Sum(item => item.Weight);
        var accumulated = 0.0;
        foreach (var item in ordered)
        {
            accumulated += item.Weight;
            if (accumulated / total >= quantile)
            {
                return item.Value;
            }
        }

        return ordered[^1].Value;
    }

    private static double WeightedAverage(IEnumerable<(double Value, double Weight)> items)
    {
        var sumWeight = 0.0;
        var sumValue = 0.0;
        foreach (var item in items)
        {
            var weight = Math.Max(0, item.Weight);
            if (weight > 0 && double.IsFinite(item.Value))
            {
                sumWeight += weight;
                sumValue += weight * item.Value;
            }
        }

        return sumWeight > 0 ? sumValue / sumWeight : 0;
    }

    private static SlopeStats MakeSlopeStats(
        IReadOnlyList<NormalizedSample> samples,
        double cutoff,
        double current,
        ForecastParameters parameters,
        double weeklyWindowMinutes)
    {
        var first = samples.FirstOrDefault() ?? new NormalizedSample(0, 0, current);
        var periodSlope = cutoff > 0 ? current / cutoff : 0;
        var observedSlope = cutoff > first.OffsetMinutes
            ? (current - first.UsedPercent) / (cutoff - first.OffsetMinutes)
            : periodSlope;
        var recencyWindow = Math.Max(60, parameters.RecencyHalfLifeHours * 60);
        var backValue = ValueAt(Math.Max(0, cutoff - recencyWindow), samples, first.UsedPercent);
        var recentWindowSlope = (current - backValue) / Math.Min(recencyWindow, Math.Max(1, cutoff));

        var sumWeight = 0.0;
        var sumX = 0.0;
        var sumY = 0.0;
        var sumXx = 0.0;
        var sumXy = 0.0;
        foreach (var point in samples.Where(point => point.OffsetMinutes <= cutoff))
        {
            var weight = RecencyWeight(point.OffsetMinutes, cutoff, recencyWindow);
            sumWeight += weight;
            sumX += weight * point.OffsetMinutes;
            sumY += weight * point.UsedPercent;
            sumXx += weight * point.OffsetMinutes * point.OffsetMinutes;
            sumXy += weight * point.OffsetMinutes * point.UsedPercent;
        }

        var denominator = sumWeight * sumXx - sumX * sumX;
        var weightedSlope = denominator != 0
            ? Math.Max(0, (sumWeight * sumXy - sumX * sumY) / denominator)
            : observedSlope;
        var optimisticSlope = Math.Max(0, 0.60 * observedSlope + 0.25 * periodSlope + 0.15 * weightedSlope);
        var pessimisticSlope = Math.Max(
            0,
            0.18 * periodSlope + 0.22 * weightedSlope + 0.60 * Math.Max(recentWindowSlope, weightedSlope));

        return new SlopeStats(
            periodSlope,
            observedSlope,
            recentWindowSlope,
            weightedSlope,
            periodSlope,
            optimisticSlope,
            pessimisticSlope,
            current + periodSlope * Math.Max(0, weeklyWindowMinutes - cutoff));
    }

    private static UsageSession? ChoosePrototype(
        IReadOnlyList<UsageSession> sessions,
        double cutoff,
        ForecastParameters parameters,
        ForecastMode mode)
    {
        var halfLife = parameters.RecencyHalfLifeHours * 60;
        var weighted = sessions
            .Select(session =>
            {
                var highBoost = session.IsIntense ? 1.25 : 1.0;
                return (Session: session, Weight: RecencyWeight(session.EndMinutes, cutoff, halfLife) * highBoost);
            })
            .ToArray();
        if (weighted.Length == 0)
        {
            return null;
        }

        var targetGain = WeightedQuantile(weighted.Select(item => (item.Session.GainPercent, item.Weight)), mode.Quantile);
        var best = weighted[0];
        var bestScore = double.PositiveInfinity;
        foreach (var item in weighted)
        {
            var score = Math.Abs(item.Session.GainPercent - targetGain) / Math.Max(1, targetGain) - 0.08 * item.Weight;
            if (score < bestScore)
            {
                bestScore = score;
                best = item;
            }
        }

        return best.Session;
    }

    private static (double Duration, IReadOnlyList<SessionProfilePoint> Profile) CloneProfile(
        UsageSession? session,
        double fallbackDuration)
    {
        if (session is not null)
        {
            return (session.DurationMinutes, session.Profile);
        }

        var duration = fallbackDuration;
        return (
            duration,
            [
                new SessionProfilePoint(0, 0),
                new SessionProfilePoint(duration * 0.35, 0.45),
                new SessionProfilePoint(duration * 0.70, 0.82),
                new SessionProfilePoint(duration, 1)
            ]);
    }

    private static double ProfileValue(
        IReadOnlyList<SessionProfilePoint> profile,
        double duration,
        double deltaMinutes)
    {
        if (deltaMinutes <= 0)
        {
            return 0;
        }

        if (deltaMinutes >= duration)
        {
            return 1;
        }

        if (profile.Count <= 1)
        {
            return deltaMinutes >= duration ? 1 : 0;
        }

        for (var index = 1; index < profile.Count; index++)
        {
            var previous = profile[index - 1];
            var current = profile[index];
            if (deltaMinutes <= current.RelativeMinutes)
            {
                var span = Math.Max(1e-6, current.RelativeMinutes - previous.RelativeMinutes);
                var fraction = Clamp((deltaMinutes - previous.RelativeMinutes) / span, 0, 1);
                return previous.CumulativeFraction +
                    (current.CumulativeFraction - previous.CumulativeFraction) * fraction;
            }
        }

        return 1;
    }

    private static string CandidateSourceLabel(CandidateSource source) =>
        source switch
        {
            CandidateSource.Daily => "daily echo",
            CandidateSource.Interval => "interval rhythm",
            CandidateSource.Continuation => "active continuation",
            _ => ""
        };

    private static IReadOnlyList<FutureSessionCandidate> MergeCandidates(
        IReadOnlyList<FutureSessionCandidate> candidates,
        double mergeGap)
    {
        if (candidates.Count == 0)
        {
            return [];
        }

        var sorted = candidates.OrderBy(candidate => candidate.StartMinutes).ToArray();
        var groups = new List<List<FutureSessionCandidate>>();
        var group = new List<FutureSessionCandidate> { sorted[0] };
        foreach (var candidate in sorted.Skip(1))
        {
            if (candidate.StartMinutes - (group.LastOrDefault()?.StartMinutes ?? candidate.StartMinutes) <= mergeGap)
            {
                group.Add(candidate);
            }
            else
            {
                groups.Add(group);
                group = [candidate];
            }
        }

        groups.Add(group);
        return groups
            .Select(items =>
            {
                var sumWeight = items.Sum(candidate => candidate.Score);
                var safeWeight = sumWeight == 0 ? 1 : sumWeight;
                var start = items.Sum(candidate => candidate.StartMinutes * candidate.Score) / safeWeight;
                var duration = WeightedAverage(items.Select(candidate => (candidate.DurationMinutes, candidate.Score)));
                var gainAverage = WeightedAverage(items.Select(candidate => (candidate.GainPercent, candidate.Score)));
                var gainMax = items.Max(candidate => candidate.GainPercent);
                var gain = 0.55 * gainMax + 0.45 * gainAverage;
                var best = items.MaxBy(candidate => candidate.Score * candidate.GainPercent) ?? items[0];
                var labels = string.Join(" + ", OrderedUnique(items.Select(candidate => CandidateSourceLabel(candidate.Source))));
                return best with
                {
                    StartMinutes = start,
                    DurationMinutes = duration == 0 ? items[0].DurationMinutes : duration,
                    GainPercent = gain,
                    SourceLabel = labels,
                    MergedCount = items.Count
                };
            })
            .OrderBy(candidate => candidate.StartMinutes)
            .ToArray();
    }

    private static IReadOnlyList<FutureSessionCandidate> GenerateCandidates(
        IReadOnlyList<UsageSession> sessions,
        IReadOnlyList<UsageChangeEvent> events,
        double cutoff,
        double endMinutes,
        ForecastParameters parameters,
        ForecastMode mode)
    {
        var halfLife = parameters.RecencyHalfLifeHours * 60;
        var rhythmStrength = parameters.DailyRhythmStrengthPercent / 100;
        var frequencyAcceleration = parameters.FrequencyAccelerationPercent / 100;
        var prototype = ChoosePrototype(sessions, cutoff, parameters, mode);
        var fallbackGainItems = sessions.Select(session =>
        {
            var weight = RecencyWeight(session.EndMinutes, cutoff, halfLife) * (session.IsIntense ? 1.2 : 1.0);
            return (session.GainPercent, weight);
        });
        var typicalGain = Math.Max(
            0.3,
            NonZeroOr(
                WeightedQuantile(fallbackGainItems, mode.Quantile),
                NonZeroOr(WeightedAverage(fallbackGainItems), 1)));
        var defaultProfile = CloneProfile(
            prototype,
            Math.Min(240, Math.Max(60, parameters.MaxIdleGapInsideSessionMinutes)));
        var candidates = new List<FutureSessionCandidate>();

        foreach (var session in sessions)
        {
            var weight = RecencyWeight(session.EndMinutes, cutoff, halfLife);
            var cycles = (int)Math.Ceiling((endMinutes - session.StartMinutes) / 1440) + 1;
            if (cycles < 1)
            {
                continue;
            }

            for (var index = 1; index <= cycles; index++)
            {
                var start = session.StartMinutes + 1440 * index;
                if (start <= cutoff || start > endMinutes)
                {
                    continue;
                }

                var score = Math.Max(0.05, rhythmStrength * (0.35 + 0.65 * weight) * (session.IsIntense ? 1.12 : 0.92));
                var sourceScale = Math.Max(0.08, score);
                candidates.Add(new FutureSessionCandidate(
                    start,
                    session.DurationMinutes,
                    session.GainPercent * sourceScale,
                    session.GainPercent,
                    score,
                    CandidateSource.Daily,
                    CandidateSourceLabel(CandidateSource.Daily),
                    1,
                    mode.Name,
                    session.Profile));
            }
        }

        var starts = sessions.Select(session => session.StartMinutes).Order().ToArray();
        if (starts.Length >= 2)
        {
            var gapItems = new List<(double Value, double Weight)>();
            for (var index = 1; index < starts.Length; index++)
            {
                var gap = starts[index] - starts[index - 1];
                if (gap is >= 20 and <= 2400)
                {
                    gapItems.Add((gap, RecencyWeight(starts[index], cutoff, halfLife)));
                }
            }

            var selectedGap = NonZeroOr(WeightedQuantile(gapItems, mode.GapQuantile), 480);
            var accelerationMultiplier = Math.Exp(-frequencyAcceleration * mode.AccelSensitivity);
            selectedGap = Clamp(selectedGap * mode.GapFactor * accelerationMultiplier, 75, 1440);
            var start = (starts.LastOrDefault(cutoff)) + selectedGap;
            var count = 0;
            while (start <= endMinutes && count < 18)
            {
                if (start > cutoff)
                {
                    var score = Math.Max(0.02, (1 - rhythmStrength) * 0.72 * mode.IntervalStrength);
                    candidates.Add(new FutureSessionCandidate(
                        start,
                        defaultProfile.Duration,
                        typicalGain * score,
                        typicalGain,
                        score,
                        CandidateSource.Interval,
                        CandidateSourceLabel(CandidateSource.Interval),
                        1,
                        mode.Name,
                        defaultProfile.Profile));
                }

                var recurrenceFactor = Clamp(1 - frequencyAcceleration * 0.05, 0.72, 1.18);
                start += selectedGap * Math.Pow(recurrenceFactor, count + 1);
                count++;
            }
        }

        if (events.LastOrDefault() is { } lastEvent)
        {
            var sinceLast = cutoff - lastEvent.OffsetMinutes;
            if (sinceLast >= 0 && sinceLast <= parameters.MaxIdleGapInsideSessionMinutes)
            {
                var score = mode.ContinuationStrength *
                    (1 - sinceLast / Math.Max(1, parameters.MaxIdleGapInsideSessionMinutes));
                if (score > 0.01)
                {
                    var delay = Math.Max(8, Math.Min(90, parameters.MaxIdleGapInsideSessionMinutes * mode.ContinuationDelayFactor));
                    candidates.Add(new FutureSessionCandidate(
                        cutoff + delay,
                        defaultProfile.Duration,
                        typicalGain * score,
                        typicalGain,
                        score,
                        CandidateSource.Continuation,
                        CandidateSourceLabel(CandidateSource.Continuation),
                        1,
                        mode.Name,
                        defaultProfile.Profile));
                }
            }
        }

        return MergeCandidates(candidates, parameters.MergeNearbyFutureSessionCandidatesMinutes)
            .Where(candidate => candidate.StartMinutes <= endMinutes)
            .ToArray();
    }

    private static ScenarioForecast MakeForecast(
        IReadOnlyList<UsageSession> sessions,
        IReadOnlyList<UsageChangeEvent> events,
        double cutoff,
        double endMinutes,
        double current,
        ForecastParameters parameters,
        SlopeStats slopes,
        ForecastMode mode)
    {
        var step = Math.Max(5, parameters.ForecastResolutionMinutes);
        var baseSlope = mode.Name == ForecastScenarioName.Optimistic
            ? slopes.OptimisticSlopePercentPerMinute
            : slopes.PessimisticSlopePercentPerMinute;
        var slope = baseSlope * mode.LinearScale;
        var allCandidates = GenerateCandidates(sessions, events, cutoff, endMinutes, parameters, mode)
            .Select(candidate => candidate with { GainPercent = candidate.GainPercent * mode.ActivityScale })
            .ToArray();
        var returnedCandidates = parameters.IncludeCandidateDetails ? allCandidates : [];
        var blend = Clamp(parameters.LinearSessionBlendPercent / 100, 0, 1);
        var idleSlope = parameters.BackgroundIdleDriftPercentPerDay / 1440;
        var points = new List<ForecastPoint>();
        var lastUsed = current;
        var offset = cutoff;
        while (offset <= endMinutes + 1e-6)
        {
            var deltaMinutes = offset - cutoff;
            var linearDelta = slope * deltaMinutes;
            var sessionDelta = allCandidates.Sum(candidate =>
                candidate.GainPercent * ProfileValue(candidate.Profile, candidate.DurationMinutes, offset - candidate.StartMinutes));
            var used = current + blend * linearDelta + (1 - blend) * sessionDelta + idleSlope * deltaMinutes;
            if (parameters.CapForecastAt100Percent)
            {
                used = Math.Min(100, used);
            }

            used = Math.Max(lastUsed, used);
            points.Add(new ForecastPoint(offset, used));
            lastUsed = used;
            offset += step;
        }

        if (points.LastOrDefault() is { } last && last.OffsetMinutes < endMinutes)
        {
            points.Add(new ForecastPoint(endMinutes, last.UsedPercent));
        }

        return new ScenarioForecast(
            mode.Name,
            points,
            returnedCandidates,
            slope,
            points.LastOrDefault()?.UsedPercent ?? current,
            FirstCrossing(points),
            allCandidates.Sum(candidate => candidate.GainPercent));
    }

    private static IReadOnlyList<ForecastPoint> MakeLinearReference(
        double cutoff,
        double endMinutes,
        double current,
        ForecastParameters parameters,
        SlopeStats slopes)
    {
        var step = Math.Max(5, parameters.ForecastResolutionMinutes);
        var points = new List<ForecastPoint>();
        var lastUsed = current;
        var offset = cutoff;
        while (offset <= endMinutes + 1e-6)
        {
            var used = current + slopes.LinearReferenceSlopePercentPerMinute * (offset - cutoff);
            if (parameters.CapForecastAt100Percent)
            {
                used = Math.Min(100, used);
            }

            used = Math.Max(lastUsed, used);
            points.Add(new ForecastPoint(offset, used));
            lastUsed = used;
            offset += step;
        }

        if (points.LastOrDefault() is { } last && last.OffsetMinutes < endMinutes)
        {
            points.Add(new ForecastPoint(endMinutes, last.UsedPercent));
        }

        return points;
    }

    private static IEnumerable<string> OrderedUnique(IEnumerable<string> values)
    {
        var seen = new HashSet<string>();
        foreach (var value in values)
        {
            if (seen.Add(value))
            {
                yield return value;
            }
        }
    }

    private static double Clamp(double value, double lower, double upper) => Math.Max(lower, Math.Min(upper, value));

    private static double NonZeroOr(double value, double replacement) => value == 0 ? replacement : value;

    private sealed record NormalizedSnapshot(
        double WeeklyWindowMinutes,
        double ElapsedWindowMinutes,
        double WeeklyUsedPercent,
        IReadOnlyList<NormalizedSample> Samples);

    private sealed record NormalizedSample(double OffsetMinutes, double OffsetSeconds, double UsedPercent);

    private sealed record ForecastMode(
        ForecastScenarioName Name,
        double Quantile,
        double GapQuantile,
        double GapFactor,
        double AccelSensitivity,
        double IntervalStrength,
        double ContinuationStrength,
        double ContinuationDelayFactor,
        double ActivityScale,
        double LinearScale);
}
