using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TokenCoffee.Core.Codex;

public sealed class CodexNativeClient : ICodexClient
{
    private readonly CodexConfiguration configuration;
    private readonly HttpClient httpClient;
    private readonly IAuthTokenStore tokenStore;

    public CodexNativeClient(
        CodexConfiguration? configuration = null,
        HttpClient? httpClient = null,
        IAuthTokenStore? tokenStore = null)
    {
        this.configuration = configuration ?? CodexConfiguration.Default;
        this.httpClient = httpClient ?? new HttpClient();
        this.tokenStore = tokenStore ?? AuthTokenStoreFactory.Default();
    }

    public async Task<CodexRateLimitFetchResult> FetchAsync(CancellationToken cancellationToken = default)
    {
        var tokens = await ValidTokensAsync(refreshIfNeeded: true, cancellationToken).ConfigureAwait(false)
            ?? throw new CodexClientException("Codex needs ChatGPT sign-in.", needsSignIn: true);
        var account = AccountSnapshot(tokens);

        try
        {
            var response = await FetchRateLimitsAsync(tokens, cancellationToken).ConfigureAwait(false);
            return new CodexRateLimitFetchResult(response, account);
        }
        catch (CodexClientException error) when (error.Unauthorized)
        {
            var refreshed = await RefreshStoredTokensAsync(cancellationToken).ConfigureAwait(false);
            var response = await FetchRateLimitsAsync(refreshed, cancellationToken).ConfigureAwait(false);
            return new CodexRateLimitFetchResult(response, AccountSnapshot(refreshed));
        }
    }

    public async Task<CodexDeviceCodeLogin> BeginDeviceCodeLoginAsync(CancellationToken cancellationToken = default)
    {
        var deviceCode = await RequestDeviceCodeAsync(cancellationToken).ConfigureAwait(false);
        return new CodexDeviceCodeLogin(deviceCode.DeviceAuthId, deviceCode.VerificationUrl, deviceCode.UserCode);
    }

    public async Task<CodexAuthTokens> CompleteDeviceCodeLoginAsync(
        string deviceAuthId,
        string userCode,
        CancellationToken cancellationToken = default)
    {
        var deviceCode = new CodexNativeDeviceCode(
            deviceAuthId,
            userCode,
            configuration.DeviceVerificationUrl,
            TimeSpan.FromSeconds(5));
        var startedAt = DateTimeOffset.Now;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DateTimeOffset.Now - startedAt >= configuration.DeviceLoginTimeout)
            {
                throw new CodexClientException("Codex sign-in timed out.");
            }

            var tokenCode = await PollDeviceCodeAsync(deviceCode, cancellationToken).ConfigureAwait(false);
            if (tokenCode is not null)
            {
                var tokens = await ExchangeCodeForTokensAsync(tokenCode, cancellationToken).ConfigureAwait(false);
                await tokenStore.SaveAsync(tokens, cancellationToken).ConfigureAwait(false);
                return tokens;
            }

            var interval = configuration.DevicePollIntervalOverride ?? deviceCode.Interval;
            await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
        }
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default) =>
        tokenStore.DeleteAsync(cancellationToken);

    public async Task<CodexAuthTokens?> ValidTokensAsync(
        bool refreshIfNeeded,
        CancellationToken cancellationToken = default)
    {
        var tokens = await tokenStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (tokens is null)
        {
            return null;
        }

        return refreshIfNeeded && ShouldRefresh(tokens)
            ? await RefreshStoredTokensAsync(cancellationToken).ConfigureAwait(false)
            : tokens;
    }

    public CodexAccountSnapshot AccountSnapshot(CodexAuthTokens tokens)
    {
        var claims = CodexJwtClaims.Parse(tokens.IdToken);
        return new CodexAccountSnapshot("chatgpt", claims.Email, claims.PlanType);
    }

    private async Task<CodexNativeDeviceCode> RequestDeviceCodeAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration.DeviceUserCodeUrl)
        {
            Content = JsonContent.Create(new DeviceUserCodeRequest(configuration.ClientId))
        };
        request.Headers.UserAgent.ParseAdd(configuration.UserAgent);

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new CodexClientException(
                response.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? "Codex device-code login is unavailable."
                    : $"Device-code login failed with HTTP {(int)response.StatusCode}: {body}");
        }

        var decoded = JsonSerializer.Deserialize<DeviceUserCodeResponse>(body, JsonOptions.Default)
            ?? throw new CodexClientException("Invalid Codex device-code response.");
        return new CodexNativeDeviceCode(
            decoded.DeviceAuthId,
            decoded.UserCode ?? decoded.UserCodeFallback ?? throw new CodexClientException("Codex device-code response was missing a user code."),
            configuration.DeviceVerificationUrl,
            TimeSpan.FromSeconds(decoded.Interval ?? 5));
    }

    private async Task<DeviceTokenSuccessResponse?> PollDeviceCodeAsync(
        CodexNativeDeviceCode deviceCode,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration.DeviceTokenUrl)
        {
            Content = JsonContent.Create(new DeviceTokenRequest(deviceCode.DeviceAuthId, deviceCode.UserCode))
        };
        request.Headers.UserAgent.ParseAdd(configuration.UserAgent);

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return JsonSerializer.Deserialize<DeviceTokenSuccessResponse>(body, JsonOptions.Default)
                ?? throw new CodexClientException("Invalid Codex device-token response.");
        }

        if (response.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        throw new CodexClientException($"Device-code login failed with HTTP {(int)response.StatusCode}: {body}");
    }

    private async Task<CodexAuthTokens> ExchangeCodeForTokensAsync(
        DeviceTokenSuccessResponse code,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration.TokenUrl)
        {
            Content = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("grant_type", "authorization_code"),
                new KeyValuePair<string, string>("code", code.AuthorizationCode),
                new KeyValuePair<string, string>("redirect_uri", configuration.DeviceCallbackUrl.AbsoluteUri),
                new KeyValuePair<string, string>("client_id", configuration.ClientId),
                new KeyValuePair<string, string>("code_verifier", code.CodeVerifier)
            ])
        };
        request.Headers.UserAgent.ParseAdd(configuration.UserAgent);

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw MapAuthStatus(response, body);
        }

        var decoded = JsonSerializer.Deserialize<TokenResponse>(body, JsonOptions.Default)
            ?? throw new CodexClientException("Invalid Codex token response.");
        if (decoded.IdToken is null || decoded.AccessToken is null || decoded.RefreshToken is null)
        {
            throw new CodexClientException("Token exchange response was missing tokens.");
        }

        return new CodexAuthTokens(decoded.IdToken, decoded.AccessToken, decoded.RefreshToken, DateTimeOffset.Now);
    }

    private async Task<CodexAuthTokens> RefreshStoredTokensAsync(CancellationToken cancellationToken)
    {
        var tokens = await tokenStore.LoadAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new CodexClientException("Codex needs ChatGPT sign-in.", needsSignIn: true);
        return await RefreshStoredTokensAsync(tokens, cancellationToken).ConfigureAwait(false);
    }

    private async Task<CodexAuthTokens> RefreshStoredTokensAsync(
        CodexAuthTokens tokens,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration.TokenUrl)
        {
            Content = JsonContent.Create(new TokenRefreshRequest(
                configuration.ClientId,
                "refresh_token",
                tokens.RefreshToken))
        };
        request.Headers.UserAgent.ParseAdd(configuration.UserAgent);

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            if ((int)response.StatusCode is 400 or 401 or 403)
            {
                await tokenStore.DeleteAsync(cancellationToken).ConfigureAwait(false);
                throw new CodexClientException("Codex needs ChatGPT sign-in.", needsSignIn: true);
            }

            throw MapAuthStatus(response, body);
        }

        var decoded = JsonSerializer.Deserialize<TokenResponse>(body, JsonOptions.Default)
            ?? throw new CodexClientException("Invalid Codex token refresh response.");
        var refreshed = new CodexAuthTokens(
            decoded.IdToken ?? tokens.IdToken,
            decoded.AccessToken ?? tokens.AccessToken,
            decoded.RefreshToken ?? tokens.RefreshToken,
            DateTimeOffset.Now);
        await tokenStore.SaveAsync(refreshed, cancellationToken).ConfigureAwait(false);
        return refreshed;
    }

    private async Task<CodexRateLimitsResponse> FetchRateLimitsAsync(
        CodexAuthTokens tokens,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, configuration.UsageUrl);
        request.Headers.UserAgent.ParseAdd(configuration.UserAgent);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        var claims = CodexJwtClaims.Parse(tokens.IdToken);
        if (!string.IsNullOrWhiteSpace(claims.AccountId))
        {
            request.Headers.TryAddWithoutValidation("ChatGPT-Account-ID", claims.AccountId);
        }

        if (claims.IsFedRamp)
        {
            request.Headers.TryAddWithoutValidation("X-OpenAI-Fedramp", "true");
        }

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw (int)response.StatusCode is 401 or 403
                ? new CodexClientException("Codex sign-in expired.", unauthorized: true)
                : new CodexClientException($"Codex usage service returned HTTP {(int)response.StatusCode}: {body}");
        }

        return CodexUsageMapper.Map(body);
    }

    private bool ShouldRefresh(CodexAuthTokens tokens)
    {
        if (DateTimeOffset.Now - tokens.LastRefresh >= configuration.TokenRefreshInterval)
        {
            return true;
        }

        var expiration = CodexJwtClaims.Parse(tokens.AccessToken).Expiration;
        return expiration is not null && expiration.Value - DateTimeOffset.Now <= configuration.AccessTokenRefreshSkew;
    }

    private static CodexClientException MapAuthStatus(HttpResponseMessage response, string body)
    {
        return response.StatusCode == System.Net.HttpStatusCode.Unauthorized
            ? new CodexClientException("Codex sign-in expired.", unauthorized: true)
            : new CodexClientException($"Codex auth service returned HTTP {(int)response.StatusCode}: {body}");
    }
}

public sealed class CodexClientException(
    string message,
    bool needsSignIn = false,
    bool unauthorized = false) : Exception(message)
{
    public bool NeedsSignIn { get; } = needsSignIn;

    public bool Unauthorized { get; } = unauthorized;
}

internal sealed record CodexNativeDeviceCode(
    string DeviceAuthId,
    string UserCode,
    Uri VerificationUrl,
    TimeSpan Interval);

internal sealed record DeviceUserCodeRequest(
    [property: JsonPropertyName("client_id")] string ClientId);

internal sealed record DeviceUserCodeResponse(
    [property: JsonPropertyName("device_auth_id")] string DeviceAuthId,
    [property: JsonPropertyName("user_code")] string? UserCode,
    [property: JsonPropertyName("usercode")] string? UserCodeFallback,
    [property: JsonPropertyName("interval")] int? Interval);

internal sealed record DeviceTokenRequest(
    [property: JsonPropertyName("device_auth_id")] string DeviceAuthId,
    [property: JsonPropertyName("user_code")] string UserCode);

internal sealed record DeviceTokenSuccessResponse(
    [property: JsonPropertyName("authorization_code")] string AuthorizationCode,
    [property: JsonPropertyName("code_challenge")] string CodeChallenge,
    [property: JsonPropertyName("code_verifier")] string CodeVerifier);

internal sealed record TokenRefreshRequest(
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("grant_type")] string GrantType,
    [property: JsonPropertyName("refresh_token")] string RefreshToken);

internal sealed record TokenResponse(
    [property: JsonPropertyName("id_token")] string? IdToken,
    [property: JsonPropertyName("access_token")] string? AccessToken,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken);

internal static class JsonOptions
{
    public static JsonSerializerOptions Default { get; } = new(JsonSerializerDefaults.Web);
}
