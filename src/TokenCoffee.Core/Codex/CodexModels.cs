using System.Text.Json.Serialization;

namespace TokenCoffee.Core.Codex;

public sealed record CodexAccountSnapshot(string Type, string? Email, string? PlanType);

public sealed record CodexDeviceCodeLogin(string? LoginId, Uri? VerificationUrl, string? UserCode);

public sealed record CodexRateLimitFetchResult(CodexRateLimitsResponse Response, CodexAccountSnapshot? Account);

public sealed record CodexRateLimitsResponse(
    RateLimitSnapshot RateLimits,
    IReadOnlyDictionary<string, RateLimitSnapshot>? RateLimitsByLimitId = null)
{
    [JsonIgnore]
    public RateLimitSnapshot CodexSnapshot =>
        RateLimitsByLimitId is not null && RateLimitsByLimitId.TryGetValue("codex", out var snapshot)
            ? snapshot
            : RateLimits;
}

public sealed record RateLimitSnapshot(
    string? LimitId,
    string? LimitName,
    RateLimitWindow? Primary,
    RateLimitWindow? Secondary,
    CreditsSnapshot? Credits,
    string? PlanType,
    string? RateLimitReachedType);

public sealed record RateLimitWindow(
    double UsedPercent,
    int? WindowDurationMins,
    long? ResetsAt)
{
    [JsonIgnore]
    public DateTimeOffset? ResetDate =>
        ResetsAt is null ? null : DateTimeOffset.FromUnixTimeSeconds(ResetsAt.Value);
}

public sealed record CreditsSnapshot(bool HasCredits, bool Unlimited, string? Balance);

public sealed record CodexAuthTokens(
    string IdToken,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset LastRefresh);
