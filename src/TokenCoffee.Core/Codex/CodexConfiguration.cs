namespace TokenCoffee.Core.Codex;

public sealed record CodexConfiguration(
    Uri IssuerBaseUrl,
    Uri BackendBaseUrl,
    string ClientId,
    TimeSpan DeviceLoginTimeout,
    TimeSpan TokenRefreshInterval,
    TimeSpan AccessTokenRefreshSkew,
    TimeSpan? DevicePollIntervalOverride,
    string UserAgent)
{
    public static CodexConfiguration Default { get; } = new(
        new Uri("https://auth.openai.com"),
        new Uri("https://chatgpt.com/backend-api"),
        "app_EMoamEEZ73f0CkXaXp7hrann",
        TimeSpan.FromMinutes(15),
        TimeSpan.FromDays(8),
        TimeSpan.FromMinutes(5),
        null,
        "TokenCoffeeWin");

    public Uri DeviceUserCodeUrl => Append(IssuerBaseUrl, "api/accounts/deviceauth/usercode");

    public Uri DeviceTokenUrl => Append(IssuerBaseUrl, "api/accounts/deviceauth/token");

    public Uri DeviceVerificationUrl => Append(IssuerBaseUrl, "codex/device");

    public Uri DeviceCallbackUrl => Append(IssuerBaseUrl, "deviceauth/callback");

    public Uri TokenUrl => Append(IssuerBaseUrl, "oauth/token");

    public Uri UsageUrl =>
        BackendBaseUrl.AbsolutePath.Contains("/backend-api", StringComparison.Ordinal)
            ? Append(BackendBaseUrl, "wham/usage")
            : Append(BackendBaseUrl, "api/codex/usage");

    private static Uri Append(Uri baseUrl, string path) =>
        new($"{baseUrl.AbsoluteUri.TrimEnd('/')}/{path.TrimStart('/')}");
}
