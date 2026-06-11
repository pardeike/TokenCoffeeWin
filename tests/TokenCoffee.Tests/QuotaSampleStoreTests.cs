using TokenCoffee.Core.Quota;

namespace TokenCoffee.Tests;

public sealed class QuotaSampleStoreTests
{
    [Fact]
    public void MergeSamplesDeduplicatesAndRetainsNewest()
    {
        var capturedAt = new DateTimeOffset(2026, 6, 11, 10, 0, 0, TimeSpan.Zero);
        var resetAt = capturedAt.AddDays(1);
        var older = Sample(capturedAt, resetAt, 40);
        var newer = Sample(capturedAt, resetAt, 41);

        var merged = QuotaSampleStore.MergeSamples([older, newer]);

        Assert.Single(merged);
        Assert.Equal(41, merged[0].WeeklyUsedPercent);
    }

    [Fact]
    public async Task StoreRoundTripsJsonLines()
    {
        var directory = Path.Combine(Path.GetTempPath(), "TokenCoffeeWinTests", Guid.NewGuid().ToString("N"));
        var store = new QuotaSampleStore(Path.Combine(directory, "quota-samples.jsonl"));
        var sample = Sample(DateTimeOffset.Now, DateTimeOffset.Now.AddDays(1), 55);

        await store.MergeAsync([sample]);
        var loaded = await store.LoadAsync();

        Assert.Single(loaded);
        Assert.Equal(55, loaded[0].WeeklyUsedPercent);
    }

    private static QuotaSample Sample(DateTimeOffset capturedAt, DateTimeOffset resetAt, double percent)
    {
        return new QuotaSample(
            QuotaSample.Normalize(capturedAt),
            "codex",
            "Codex",
            percent,
            10_080,
            QuotaSample.Normalize(resetAt),
            12,
            300,
            QuotaSample.Normalize(capturedAt.AddHours(5)),
            "pro",
            null);
    }
}
