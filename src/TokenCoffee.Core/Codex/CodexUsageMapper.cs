using System.Text.Json;

namespace TokenCoffee.Core.Codex;

internal static class CodexUsageMapper
{
    public static CodexRateLimitsResponse Map(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var planType = GetString(root, "plan_type") ?? "";
        var rateLimitReachedType = GetString(GetObject(root, "rate_limit_reached_type"), "kind");
        var primary = MapBucket(
            "codex",
            null,
            GetObject(root, "rate_limit"),
            GetObject(root, "credits"),
            planType,
            rateLimitReachedType);

        var buckets = new Dictionary<string, RateLimitSnapshot>(StringComparer.Ordinal)
        {
            ["codex"] = primary
        };

        if (root.TryGetProperty("additional_rate_limits", out var additional)
            && additional.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in additional.EnumerateArray())
            {
                var limitId = GetString(item, "metered_feature");
                if (string.IsNullOrWhiteSpace(limitId))
                {
                    continue;
                }

                buckets[limitId] = MapBucket(
                    limitId,
                    GetString(item, "limit_name"),
                    GetObject(item, "rate_limit"),
                    null,
                    planType,
                    null);
            }
        }

        if (!buckets.Values.Any(HasUsageData))
        {
            throw new CodexClientException("Codex usage response contained no rate-limit buckets.");
        }

        return new CodexRateLimitsResponse(primary, buckets);
    }

    private static RateLimitSnapshot MapBucket(
        string limitId,
        string? limitName,
        JsonElement? rateLimit,
        JsonElement? credits,
        string planType,
        string? rateLimitReachedType)
    {
        return new RateLimitSnapshot(
            limitId,
            limitName,
            MapWindow(GetObject(rateLimit, "primary_window")),
            MapWindow(GetObject(rateLimit, "secondary_window")),
            MapCredits(credits),
            planType,
            rateLimitReachedType);
    }

    private static RateLimitWindow? MapWindow(JsonElement? window)
    {
        if (window is null)
        {
            return null;
        }

        var usedPercent = GetDouble(window.Value, "used_percent");
        var windowSeconds = GetInt(window.Value, "limit_window_seconds");
        var resetAt = GetLong(window.Value, "reset_at");
        if (usedPercent is null)
        {
            return null;
        }

        return new RateLimitWindow(
            usedPercent.Value,
            windowSeconds is null || windowSeconds <= 0 ? null : (windowSeconds.Value + 59) / 60,
            resetAt);
    }

    private static CreditsSnapshot? MapCredits(JsonElement? credits)
    {
        if (credits is null)
        {
            return null;
        }

        return new CreditsSnapshot(
            GetBool(credits.Value, "has_credits") ?? false,
            GetBool(credits.Value, "unlimited") ?? false,
            GetFlexibleString(credits.Value, "balance"));
    }

    private static bool HasUsageData(RateLimitSnapshot snapshot) =>
        snapshot.Primary is not null || snapshot.Secondary is not null || snapshot.Credits is not null;

    private static JsonElement? GetObject(JsonElement? element, string propertyName)
    {
        return element is { ValueKind: JsonValueKind.Object }
            && element.Value.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Object
            ? property
            : null;
    }

    private static string? GetString(JsonElement? element, string propertyName)
    {
        return element is { ValueKind: JsonValueKind.Object }
            && element.Value.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static string? GetFlexibleString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static double? GetDouble(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.Number when property.TryGetDouble(out var value) => value,
            JsonValueKind.String when double.TryParse(property.GetString(), out var value) => value,
            _ => null
        };
    }

    private static int? GetInt(JsonElement element, string propertyName)
    {
        var value = GetLong(element, propertyName);
        return value is null ? null : (int)value.Value;
    }

    private static long? GetLong(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.Number when property.TryGetInt64(out var value) => value,
            JsonValueKind.String when long.TryParse(property.GetString(), out var value) => value,
            _ => null
        };
    }

    private static bool? GetBool(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }
}
