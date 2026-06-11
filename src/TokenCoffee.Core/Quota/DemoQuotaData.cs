using System.Text.Json;
using System.Text.Json.Serialization;
using TokenCoffee.Core.Codex;

namespace TokenCoffee.Core.Quota;

public sealed record DemoQuotaScenario(
    DateTimeOffset Now,
    RateLimitSnapshot Snapshot,
    IReadOnlyList<QuotaSample> Samples,
    CodexAccountSnapshot? Account);

public sealed record DemoQuotaData(
    string LimitId,
    string? LimitName,
    string? PlanType,
    int WeeklyWindowMinutes,
    int ElapsedWindowMinutes,
    int? ElapsedWindowSeconds,
    double WeeklyUsedPercent,
    double FiveHourUsedPercent,
    int FiveHourResetOffsetMinutes,
    int? FiveHourResetOffsetSeconds,
    IReadOnlyList<DemoQuotaSamplePoint> Samples)
{
    public static async Task<DemoQuotaData> LoadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(filePath);
        return await JsonSerializer.DeserializeAsync<DemoQuotaData>(
                stream,
                new JsonSerializerOptions(JsonSerializerDefaults.Web),
                cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Demo quota data could not be decoded.");
    }

    public DemoQuotaScenario MakeScenario(DateTimeOffset referenceDate)
    {
        var weeklyWindowSeconds = WeeklyWindowMinutes * 60;
        var observedWindowSeconds = ElapsedWindowSeconds ?? ElapsedWindowMinutes * 60;
        var fiveHourResetOffsetSeconds = FiveHourResetOffsetSeconds ?? FiveHourResetOffsetMinutes * 60;

        if (WeeklyWindowMinutes <= 0 || observedWindowSeconds <= 0 || observedWindowSeconds >= weeklyWindowSeconds)
        {
            throw new InvalidDataException("Demo quota data has an invalid weekly window.");
        }

        if (Samples.Count == 0)
        {
            throw new InvalidDataException("Demo quota data does not contain sample points.");
        }

        var windowStart = referenceDate.AddSeconds(-observedWindowSeconds);
        var weeklyReset = windowStart.AddSeconds(weeklyWindowSeconds);
        var fiveHourReset = referenceDate.AddSeconds(fiveHourResetOffsetSeconds);
        var quotaSamples = new List<QuotaSample>();
        var previousOffset = -1;

        foreach (var point in Samples)
        {
            var offset = point.TimeOffsetSeconds;
            if (offset < 0 || offset > observedWindowSeconds)
            {
                throw new InvalidDataException($"Demo quota sample at minute {point.OffsetMinutes} is outside the observed window.");
            }

            if (offset <= previousOffset)
            {
                continue;
            }

            previousOffset = offset;
            quotaSamples.Add(MakeSample(windowStart.AddSeconds(offset), point.WeeklyUsedPercent, weeklyReset, fiveHourReset));
        }

        if (quotaSamples.Count == 0 || quotaSamples[^1].CapturedAt != referenceDate)
        {
            quotaSamples.Add(MakeSample(referenceDate, WeeklyUsedPercent, weeklyReset, fiveHourReset));
        }

        var snapshot = new RateLimitSnapshot(
            LimitId,
            LimitName,
            new RateLimitWindow(FiveHourUsedPercent, 300, fiveHourReset.ToUnixTimeSeconds()),
            new RateLimitWindow(WeeklyUsedPercent, WeeklyWindowMinutes, weeklyReset.ToUnixTimeSeconds()),
            new CreditsSnapshot(true, false, null),
            PlanType,
            null);

        return new DemoQuotaScenario(
            referenceDate,
            snapshot,
            quotaSamples,
            new CodexAccountSnapshot("chatgpt", null, PlanType));
    }

    public static DateTimeOffset ReferenceDate(bool deterministic)
    {
        if (deterministic)
        {
            return new DateTimeOffset(2026, 6, 11, 12, 0, 0, TimeSpan.Zero).ToLocalTime();
        }

        var now = DateTimeOffset.Now;
        return new DateTimeOffset(now.Year, now.Month, now.Day, 12, 0, 0, now.Offset);
    }

    private QuotaSample MakeSample(
        DateTimeOffset capturedAt,
        double weeklyUsedPercent,
        DateTimeOffset weeklyReset,
        DateTimeOffset fiveHourReset)
    {
        return new QuotaSample(
            QuotaSample.Normalize(capturedAt),
            LimitId,
            LimitName,
            weeklyUsedPercent,
            WeeklyWindowMinutes,
            QuotaSample.Normalize(weeklyReset),
            FiveHourUsedPercent,
            300,
            QuotaSample.Normalize(fiveHourReset),
            PlanType,
            null);
    }
}

public sealed record DemoQuotaSamplePoint(
    int OffsetMinutes,
    int? OffsetSeconds,
    double WeeklyUsedPercent)
{
    [JsonIgnore]
    public int TimeOffsetSeconds => OffsetSeconds ?? OffsetMinutes * 60;
}
