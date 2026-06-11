namespace TokenCoffee.Core.Quota;

internal sealed record UsageLimitSnapshot(
    string? LimitId,
    string? LimitName,
    string? PlanType,
    double? WeeklyWindowMinutes,
    double? ElapsedWindowMinutes,
    double? ElapsedWindowSeconds,
    double? WeeklyUsedPercent,
    double? FiveHourUsedPercent,
    double? FiveHourResetOffsetMinutes,
    double? FiveHourResetOffsetSeconds,
    IReadOnlyList<UsageSample> Samples);

internal sealed record UsageSample(
    double? OffsetMinutes,
    double? OffsetSeconds,
    double WeeklyUsedPercent);

internal sealed record ForecastParameters(
    double? CutoffMinutes = null,
    double MaxIdleGapInsideSessionMinutes = 12.6,
    double MergeNearbyFutureSessionCandidatesMinutes = 27.2,
    double BurstThresholdPercentPerHour = 1.41,
    double MinimumGainForIntenseClusterPercent = 0.48,
    double RecencyHalfLifeHours = 60,
    double LinearSessionBlendPercent = 35.3,
    double DailyRhythmStrengthPercent = 88.6,
    double FrequencyAccelerationPercent = 53.3,
    double BackgroundIdleDriftPercentPerDay = 12.1,
    double ForecastResolutionMinutes = 10,
    double OptimisticActivityScale = 0.335,
    double PessimisticActivityScale = 2.53,
    bool IncludeHeldoutSamples = true,
    bool IncludeCandidateDetails = true,
    bool CapForecastAt100Percent = false)
{
    public static ForecastParameters Defaults { get; } = new();
}

internal sealed record ForecastPoint(double OffsetMinutes, double UsedPercent);

internal sealed record SessionProfilePoint(double RelativeMinutes, double CumulativeFraction);

internal sealed record UsageChangeEvent(double OffsetMinutes, double UsedPercent, double DeltaPercent);

internal sealed record UsageSession(
    double StartMinutes,
    double EndMinutes,
    double RawSpanMinutes,
    double DurationMinutes,
    double GainPercent,
    double IntensityPercentPerHour,
    bool IsIntense,
    IReadOnlyList<UsageChangeEvent> Events,
    IReadOnlyList<SessionProfilePoint> Profile);

internal enum CandidateSource
{
    Daily,
    Interval,
    Continuation
}

internal enum ForecastScenarioName
{
    Optimistic,
    Pessimistic
}

internal sealed record FutureSessionCandidate(
    double StartMinutes,
    double DurationMinutes,
    double GainPercent,
    double RawGainPercent,
    double Score,
    CandidateSource Source,
    string SourceLabel,
    int MergedCount,
    ForecastScenarioName Scenario,
    IReadOnlyList<SessionProfilePoint> Profile);

internal sealed record SlopeStats(
    double PeriodSlopePercentPerMinute,
    double ObservedSlopePercentPerMinute,
    double RecentWindowSlopePercentPerMinute,
    double WeightedSlopePercentPerMinute,
    double LinearReferenceSlopePercentPerMinute,
    double OptimisticSlopePercentPerMinute,
    double PessimisticSlopePercentPerMinute,
    double LinearReferenceFinalPercent);

internal sealed record ScenarioForecast(
    ForecastScenarioName Scenario,
    IReadOnlyList<ForecastPoint> Points,
    IReadOnlyList<FutureSessionCandidate> Candidates,
    double SlopePercentPerMinute,
    double FinalUsedPercent,
    double? Crossing100Minutes,
    double SessionGainFinalPercent);

internal sealed record UsageForecastResult(
    ForecastParameters Parameters,
    double CutoffMinutes,
    double EndMinutes,
    double CurrentUsedPercent,
    IReadOnlyList<ForecastPoint> LinearReference,
    double LinearReferenceFinalPercent,
    double? LinearReferenceCrossing100Minutes,
    ScenarioForecast Optimistic,
    ScenarioForecast Pessimistic,
    IReadOnlyList<ForecastPoint> HeldoutSamples,
    IReadOnlyList<UsageChangeEvent> ChangeEvents,
    IReadOnlyList<UsageSession> Sessions,
    SlopeStats Slopes);
