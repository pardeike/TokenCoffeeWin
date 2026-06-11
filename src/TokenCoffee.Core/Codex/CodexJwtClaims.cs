using System.Text;
using System.Text.Json;

namespace TokenCoffee.Core.Codex;

public sealed record CodexJwtClaims(
    DateTimeOffset? Expiration,
    string? Email,
    string? PlanType,
    string? AccountId,
    bool IsFedRamp)
{
    public static CodexJwtClaims Parse(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2)
        {
            return new CodexJwtClaims(null, null, null, null, false);
        }

        try
        {
            var payload = DecodeBase64Url(parts[1]);
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            var profile = TryGetObject(root, "https://api.openai.com/profile");
            var auth = TryGetObject(root, "https://api.openai.com/auth");

            var expiration = TryGetDouble(root, "exp") is { } exp
                ? DateTimeOffset.FromUnixTimeSeconds((long)exp)
                : (DateTimeOffset?)null;
            var email = TryGetString(root, "email") ?? TryGetString(profile, "email");
            var accountId = TryGetString(auth, "chatgpt_account_id");
            var planType = TryGetString(auth, "chatgpt_plan_type");
            var isFedRamp = TryGetBool(auth, "chatgpt_account_is_fedramp") ?? false;

            return new CodexJwtClaims(expiration, email, planType, accountId, isFedRamp);
        }
        catch
        {
            return new CodexJwtClaims(null, null, null, null, false);
        }
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        var padding = base64.Length % 4;
        if (padding > 0)
        {
            base64 += new string('=', 4 - padding);
        }

        return Convert.FromBase64String(base64);
    }

    private static JsonElement? TryGetObject(JsonElement element, string propertyName)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Object
            ? property
            : null;
    }

    private static string? TryGetString(JsonElement? element, string propertyName)
    {
        return element is { ValueKind: JsonValueKind.Object }
            && element.Value.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static double? TryGetDouble(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var property))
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

    private static bool? TryGetBool(JsonElement? element, string propertyName)
    {
        return element is { ValueKind: JsonValueKind.Object }
            && element.Value.TryGetProperty(propertyName, out var property)
            && (property.ValueKind == JsonValueKind.True || property.ValueKind == JsonValueKind.False)
            ? property.GetBoolean()
            : null;
    }
}
