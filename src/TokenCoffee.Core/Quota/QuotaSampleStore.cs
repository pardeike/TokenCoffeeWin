using System.Text.Json;

namespace TokenCoffee.Core.Quota;

public sealed class QuotaSampleStore
{
    private readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);

    public QuotaSampleStore(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }

    public static QuotaSampleStore Default()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TokenCoffee");
        Directory.CreateDirectory(directory);
        return new QuotaSampleStore(Path.Combine(directory, "quota-samples.jsonl"));
    }

    public async Task<IReadOnlyList<QuotaSample>> LoadAsync(
        QuotaSampleRetentionPolicy? policy = null,
        DateTimeOffset? now = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath))
        {
            return [];
        }

        var lines = await File.ReadAllLinesAsync(FilePath, cancellationToken).ConfigureAwait(false);
        var samples = lines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => JsonSerializer.Deserialize<QuotaSample>(line, serializerOptions))
            .Where(sample => sample is not null)
            .Cast<QuotaSample>();

        return MergeSamples(samples, policy ?? QuotaSampleRetentionPolicy.Standard, now ?? DateTimeOffset.Now);
    }

    public async Task<IReadOnlyList<QuotaSample>> MergeAsync(
        IEnumerable<QuotaSample> samples,
        QuotaSampleRetentionPolicy? policy = null,
        DateTimeOffset? now = null,
        CancellationToken cancellationToken = default)
    {
        var effectivePolicy = policy ?? QuotaSampleRetentionPolicy.Standard;
        var existing = await LoadAsync(
            QuotaSampleRetentionPolicy.CountOnly(effectivePolicy.MaximumSampleCount * 2),
            now,
            cancellationToken).ConfigureAwait(false);
        var merged = MergeSamples(existing.Concat(samples), effectivePolicy, now ?? DateTimeOffset.Now);
        await WriteAsync(merged, cancellationToken).ConfigureAwait(false);
        return merged;
    }

    public async Task WriteAsync(IEnumerable<QuotaSample> samples, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var lines = samples.Select(sample => JsonSerializer.Serialize(sample, serializerOptions));
        await File.WriteAllLinesAsync(FilePath, lines, cancellationToken).ConfigureAwait(false);
    }

    public static IReadOnlyList<QuotaSample> MergeSamples(
        IEnumerable<QuotaSample> samples,
        QuotaSampleRetentionPolicy? policy = null,
        DateTimeOffset? now = null)
    {
        var effectivePolicy = policy ?? QuotaSampleRetentionPolicy.Standard;
        var referenceDate = now ?? DateTimeOffset.Now;
        var cutoff = effectivePolicy.MaximumSampleAge is null
            ? (DateTimeOffset?)null
            : referenceDate.Subtract(effectivePolicy.MaximumSampleAge.Value);

        return samples
            .Where(sample => cutoff is null || sample.CapturedAt >= cutoff.Value)
            .GroupBy(sample => sample.SyncIdentity)
            .Select(group => group.OrderBy(sample => sample.CapturedAt).Last())
            .OrderBy(sample => sample.CapturedAt)
            .ThenBy(sample => sample.LimitId, StringComparer.Ordinal)
            .TakeLast(Math.Max(1, effectivePolicy.MaximumSampleCount))
            .ToArray();
    }
}
