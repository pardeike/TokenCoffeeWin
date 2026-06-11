using System.Net;
using System.Text;
using System.Text.Json;
using TokenCoffee.Core.Codex;

namespace TokenCoffee.Tests;

public sealed class CodexNativeClientTests
{
    [Fact]
    public async Task BeginDeviceCodeLoginMapsDeviceCodeResponse()
    {
        var store = new MemoryTokenStore(null);
        var handler = new ScriptedHandler();
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/accounts/deviceauth/usercode", request.RequestUri?.AbsolutePath);
            Assert.Contains("TokenCoffeeWin.Tests", request.Headers.UserAgent.ToString());
            AssertJsonProperty(request, "client_id", "client-test");
            return Json(new
            {
                device_auth_id = "device-123",
                user_code = "ABCD-1234",
                interval = 1
            });
        });
        var client = MakeClient(handler, store);

        var login = await client.BeginDeviceCodeLoginAsync();

        Assert.Equal("device-123", login.LoginId);
        Assert.Equal("ABCD-1234", login.UserCode);
        Assert.Equal(new Uri("https://auth.example.test/codex/device"), login.VerificationUrl);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task BeginDeviceCodeLoginUsesLegacyUserCodeFallback()
    {
        var store = new MemoryTokenStore(null);
        var handler = new ScriptedHandler();
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/accounts/deviceauth/usercode", request.RequestUri?.AbsolutePath);
            AssertJsonProperty(request, "client_id", "client-test");
            return Json(new
            {
                device_auth_id = "device-legacy",
                usercode = "WXYZ-9876"
            });
        });
        var client = MakeClient(handler, store);

        var login = await client.BeginDeviceCodeLoginAsync();

        Assert.Equal("device-legacy", login.LoginId);
        Assert.Equal("WXYZ-9876", login.UserCode);
        Assert.Equal(new Uri("https://auth.example.test/codex/device"), login.VerificationUrl);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task CompleteDeviceCodeLoginPollsUntilTokenCodeAndSavesTokens()
    {
        var store = new MemoryTokenStore(null);
        var handler = new ScriptedHandler();
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/accounts/deviceauth/token", request.RequestUri?.AbsolutePath);
            Assert.Contains("TokenCoffeeWin.Tests", request.Headers.UserAgent.ToString());
            AssertJsonProperty(request, "device_auth_id", "device-123");
            AssertJsonProperty(request, "user_code", "ABCD-1234");
            return new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("pending")
            };
        });
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/accounts/deviceauth/token", request.RequestUri?.AbsolutePath);
            AssertJsonProperty(request, "device_auth_id", "device-123");
            AssertJsonProperty(request, "user_code", "ABCD-1234");
            return Json(new
            {
                authorization_code = "auth-code",
                code_challenge = "challenge",
                code_verifier = "verifier"
            });
        });
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/oauth/token", request.RequestUri?.AbsolutePath);
            Assert.Contains("TokenCoffeeWin.Tests", request.Headers.UserAgent.ToString());
            var body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
            Assert.Contains("grant_type=authorization_code", body);
            Assert.Contains("code=auth-code", body);
            Assert.Contains("client_id=client-test", body);
            Assert.Contains("code_verifier=verifier", body);
            return Json(new
            {
                id_token = Jwt("device@example.test", "plus", "account-device"),
                access_token = "access-device",
                refresh_token = "refresh-device"
            });
        });
        var client = MakeClient(handler, store);

        var tokens = await client.CompleteDeviceCodeLoginAsync("device-123", "ABCD-1234");

        Assert.Equal("access-device", tokens.AccessToken);
        Assert.Equal("refresh-device", tokens.RefreshToken);
        Assert.Equal("access-device", store.Tokens?.AccessToken);
        Assert.Equal("refresh-device", store.Tokens?.RefreshToken);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task FetchRefreshesStoredTokensBeforeUsageWhenTokenIsStale()
    {
        var store = new MemoryTokenStore(InitialTokens(DateTimeOffset.Now.AddDays(-9)));
        var handler = new ScriptedHandler();
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/oauth/token", request.RequestUri?.AbsolutePath);
            return Json(new
            {
                id_token = Jwt("fresh@example.test", "plus", "account-fresh"),
                access_token = "access-fresh",
                refresh_token = "refresh-fresh"
            });
        });
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/backend-api/wham/usage", request.RequestUri?.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("access-fresh", request.Headers.Authorization?.Parameter);
            Assert.True(request.Headers.TryGetValues("ChatGPT-Account-ID", out var accounts));
            Assert.Equal("account-fresh", Assert.Single(accounts));
            return Json(UsageResponse(42, 17));
        });
        var client = MakeClient(handler, store);

        var result = await client.FetchAsync();

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("fresh@example.test", result.Account?.Email);
        Assert.Equal("plus", result.Account?.PlanType);
        Assert.Equal(42, result.Response.CodexSnapshot.Secondary?.UsedPercent);
        Assert.Equal("access-fresh", store.Tokens?.AccessToken);
        Assert.Equal("refresh-fresh", store.Tokens?.RefreshToken);
    }

    [Fact]
    public async Task FetchRetriesUsageWithRefreshedTokensAfterUnauthorized()
    {
        var store = new MemoryTokenStore(InitialTokens(DateTimeOffset.Now));
        var handler = new ScriptedHandler();
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("access-old", request.Headers.Authorization?.Parameter);
            return new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("expired")
            };
        });
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/oauth/token", request.RequestUri?.AbsolutePath);
            return Json(new
            {
                id_token = Jwt("retry@example.test", "team", "account-retry"),
                access_token = "access-retry",
                refresh_token = "refresh-retry"
            });
        });
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("access-retry", request.Headers.Authorization?.Parameter);
            Assert.True(request.Headers.TryGetValues("ChatGPT-Account-ID", out var accounts));
            Assert.Equal("account-retry", Assert.Single(accounts));
            return Json(UsageResponse(64, 22));
        });
        var client = MakeClient(handler, store);

        var result = await client.FetchAsync();

        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal("retry@example.test", result.Account?.Email);
        Assert.Equal("team", result.Account?.PlanType);
        Assert.Equal(64, result.Response.CodexSnapshot.Secondary?.UsedPercent);
        Assert.Equal("access-retry", store.Tokens?.AccessToken);
        Assert.Equal("refresh-retry", store.Tokens?.RefreshToken);
    }

    [Fact]
    public async Task FetchDeletesStoredTokensWhenRefreshIsRejected()
    {
        var store = new MemoryTokenStore(InitialTokens(DateTimeOffset.Now.AddDays(-9)));
        var handler = new ScriptedHandler();
        handler.Enqueue(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/oauth/token", request.RequestUri?.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("{\"error\":\"invalid_grant\"}", Encoding.UTF8, "application/json")
            };
        });
        var client = MakeClient(handler, store);

        var error = await Assert.ThrowsAsync<CodexClientException>(() => client.FetchAsync());

        Assert.True(error.NeedsSignIn);
        Assert.Null(store.Tokens);
        Assert.Single(handler.Requests);
    }

    private static CodexNativeClient MakeClient(ScriptedHandler handler, IAuthTokenStore store)
    {
        var configuration = new CodexConfiguration(
            new Uri("https://auth.example.test"),
            new Uri("https://chat.example.test/backend-api"),
            "client-test",
            TimeSpan.FromSeconds(30),
            TimeSpan.FromDays(8),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMilliseconds(1),
            "TokenCoffeeWin.Tests");
        return new CodexNativeClient(configuration, new HttpClient(handler), store);
    }

    private static CodexAuthTokens InitialTokens(DateTimeOffset lastRefresh) =>
        new(Jwt("old@example.test", "pro", "account-old"), "access-old", "refresh-old", lastRefresh);

    private static HttpResponseMessage Json(object value) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json")
        };

    private static void AssertJsonProperty(HttpRequestMessage request, string propertyName, string expected)
    {
        var body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
        using var document = JsonDocument.Parse(body);
        Assert.Equal(expected, document.RootElement.GetProperty(propertyName).GetString());
    }

    private static object UsageResponse(double weeklyUsedPercent, double fiveHourUsedPercent)
    {
        var now = DateTimeOffset.Now;
        return new
        {
            plan_type = "pro",
            rate_limit = new
            {
                primary_window = new
                {
                    used_percent = fiveHourUsedPercent,
                    limit_window_seconds = 300 * 60,
                    reset_at = now.AddHours(2).ToUnixTimeSeconds()
                },
                secondary_window = new
                {
                    used_percent = weeklyUsedPercent,
                    limit_window_seconds = 10_080 * 60,
                    reset_at = now.AddDays(4).ToUnixTimeSeconds()
                }
            },
            credits = new
            {
                has_credits = true,
                unlimited = false,
                balance = "0"
            }
        };
    }

    private static string Jwt(string email, string planType, string accountId)
    {
        var payload = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["email"] = email,
            ["https://api.openai.com/auth"] = new Dictionary<string, object?>
            {
                ["chatgpt_plan_type"] = planType,
                ["chatgpt_account_id"] = accountId
            }
        });
        return $"{Base64Url("{}")}.{Base64Url(payload)}.signature";
    }

    private static string Base64Url(string value) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(value))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class MemoryTokenStore(CodexAuthTokens? tokens) : IAuthTokenStore
    {
        public CodexAuthTokens? Tokens { get; private set; } = tokens;

        public Task<CodexAuthTokens?> LoadAsync(CancellationToken cancellationToken = default)
        {
            _ = cancellationToken;
            return Task.FromResult(Tokens);
        }

        public Task SaveAsync(CodexAuthTokens tokens, CancellationToken cancellationToken = default)
        {
            _ = cancellationToken;
            Tokens = tokens;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(CancellationToken cancellationToken = default)
        {
            _ = cancellationToken;
            Tokens = null;
            return Task.CompletedTask;
        }
    }

    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> responses = new();

        public List<HttpRequestMessage> Requests { get; } = [];

        public void Enqueue(Func<HttpRequestMessage, HttpResponseMessage> response) =>
            responses.Enqueue(response);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            Requests.Add(request);
            if (responses.Count == 0)
            {
                throw new InvalidOperationException($"Unexpected request: {request.Method} {request.RequestUri}");
            }

            return Task.FromResult(responses.Dequeue()(request));
        }
    }
}
