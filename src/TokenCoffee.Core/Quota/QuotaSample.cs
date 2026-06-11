namespace TokenCoffee.Core.Quota;

using TokenCoffee.Core.Codex;

public sealed record QuotaSample(
    DateTimeOffset CapturedAt,
    string LimitId,
    string? LimitName,
    double WeeklyUsedPercent,
    int? WeeklyWindowMinutes,
    DateTimeOffset? WeeklyResetsAt,
    double? FiveHourUsedPercent,
    int? FiveHourWindowMinutes,
    DateTimeOffset? FiveHourResetsAt,
    string? PlanType,
    string? RateLimitReachedType)
{
    public string SyncIdentity =>
        $"{LimitId}|{SyncTimestamp(CapturedAt)}|{SyncTimestamp(WeeklyResetsAt)}";

    public static QuotaSample? FromSnapshot(RateLimitSnapshot snapshot, DateTimeOffset capturedAt)
    {
        if (snapshot.Secondary is null)
        {
            return null;
        }

        return new QuotaSample(
            Normalize(capturedAt),
            snapshot.LimitId ?? "codex",
            snapshot.LimitName,
            snapshot.Secondary.UsedPercent,
            snapshot.Secondary.WindowDurationMins,
            snapshot.Secondary.ResetDate is null ? null : Normalize(snapshot.Secondary.ResetDate.Value),
            snapshot.Primary?.UsedPercent,
            snapshot.Primary?.WindowDurationMins,
            snapshot.Primary?.ResetDate is null ? null : Normalize(snapshot.Primary.ResetDate.Value),
            snapshot.PlanType,
            snapshot.RateLimitReachedType);
    }

    public static DateTimeOffset Normalize(DateTimeOffset date) =>
        DateTimeOffset.FromUnixTimeSeconds(SyncTimestamp(date)).ToLocalTime();

    public static long SyncTimestamp(DateTimeOffset? date) =>
        date is null ? 0 : (long)Math.Round(date.Value.ToUnixTimeSeconds() + date.Value.Millisecond / 1000.0);
}

public sealed record QuotaSampleRetentionPolicy(TimeSpan? MaximumSampleAge, int MaximumSampleCount)
{
    public static QuotaSampleRetentionPolicy Standard { get; } =
        new(TimeSpan.FromDays(14), 25_000);

    public static QuotaSampleRetentionPolicy CountOnly(int maximumSampleCount) =>
        new(null, Math.Max(1, maximumSampleCount));
}
