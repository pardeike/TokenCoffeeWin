using TokenCoffee.App;
using TokenCoffee.App.Power;
using TokenCoffee.Core.Codex;
using TokenCoffee.Core.Power;
using TokenCoffee.Core.Quota;
using TokenCoffee.Core.Settings;

namespace TokenCoffee.Tests;

public sealed class AppModelDemoModeTests
{
    [Fact]
    public async Task ToggleDemoModeAppliesDemoDataAndRestoresLiveState()
    {
        var liveFetch = FetchResult(18, 12);
        var client = new FakeCodexClient
        {
            Fetch = _ => Task.FromResult(liveFetch)
        };
        using var model = MakeModel(client);

        await model.RefreshQuotaAsync();

        var liveSnapshot = model.QuotaSnapshot;
        var liveSamples = model.QuotaSamples;
        var liveProjection = model.Projection;
        var liveRefresh = model.LastQuotaRefresh;

        await model.ToggleDemoModeAsync();

        Assert.True(model.IsDemoMode);
        Assert.Equal("Disable Demo Mode", model.DemoModeMenuTitle);
        Assert.False(model.IsCodexSignedIn);
        Assert.False(model.CanPerformAuthenticationMenuAction);
        Assert.Equal(72, model.QuotaSnapshot?.Secondary?.UsedPercent);
        Assert.Equal(104, Math.Round(model.Projection.LowProjectedWeeklyUsedPercentAtReset!.Value));
        Assert.Equal(147, Math.Round(model.Projection.HighProjectedWeeklyUsedPercentAtReset!.Value));

        await model.ToggleDemoModeAsync();

        Assert.False(model.IsDemoMode);
        Assert.Equal("Enable Demo Mode", model.DemoModeMenuTitle);
        Assert.True(model.IsCodexSignedIn);
        Assert.True(model.CanPerformAuthenticationMenuAction);
        Assert.Same(liveSnapshot, model.QuotaSnapshot);
        Assert.Same(liveSamples, model.QuotaSamples);
        Assert.Equal(liveProjection, model.Projection);
        Assert.Equal(liveRefresh, model.LastQuotaRefresh);
    }

    [Fact]
    public async Task DisablingStartupDemoModeStartsLiveRuntime()
    {
        var fetchCalls = 0;
        var client = new FakeCodexClient
        {
            Fetch = _ =>
            {
                fetchCalls++;
                return Task.FromResult(FetchResult(21, 15));
            }
        };
        using var model = MakeModel(
            client,
            new AppRuntimeOptions(true, false, false, AppThemeMode.System, null));

        await model.StartAsync();

        Assert.True(model.IsDemoMode);
        Assert.Equal(72, model.QuotaSnapshot?.Secondary?.UsedPercent);
        Assert.Equal(0, fetchCalls);

        await model.ToggleDemoModeAsync();

        Assert.False(model.IsDemoMode);
        Assert.Equal(1, fetchCalls);
        Assert.Equal(21, model.QuotaSnapshot?.Secondary?.UsedPercent);
        Assert.Equal(15, model.QuotaSnapshot?.Primary?.UsedPercent);
        Assert.True(model.IsCodexSignedIn);
    }

    private static AppModel MakeModel(FakeCodexClient client, AppRuntimeOptions? options = null)
    {
        var directory = Path.Combine(Path.GetTempPath(), "TokenCoffeeWinTests", Guid.NewGuid().ToString("N"));
        return new AppModel(
            client,
            new QuotaSampleStore(Path.Combine(directory, "quota-samples.jsonl")),
            new FakePowerController(),
            new AppSettingsStore(Path.Combine(directory, "settings.json")),
            options ?? new AppRuntimeOptions(false, false, false, AppThemeMode.System, null),
            new ImmediateUiDispatcher());
    }

    private static CodexRateLimitFetchResult FetchResult(double weeklyUsedPercent, double fiveHourUsedPercent)
    {
        var now = DateTimeOffset.Now;
        var reset = now.AddDays(3);
        var snapshot = new RateLimitSnapshot(
            "codex",
            "Codex",
            new RateLimitWindow(fiveHourUsedPercent, 300, now.AddHours(1).ToUnixTimeSeconds()),
            new RateLimitWindow(weeklyUsedPercent, 10_080, reset.ToUnixTimeSeconds()),
            null,
            "pro",
            null);
        return new CodexRateLimitFetchResult(
            new CodexRateLimitsResponse(snapshot),
            new CodexAccountSnapshot("chatgpt", "andreas@example.test", "pro"));
    }

    private sealed class ImmediateUiDispatcher : IUiDispatcher
    {
        public Task InvokeAsync(Action action)
        {
            action();
            return Task.CompletedTask;
        }
    }

    private sealed class FakePowerController : IPowerController
    {
        public void Apply(PowerSessionMode mode)
        {
            _ = mode;
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeCodexClient : ICodexClient
    {
        public Func<CancellationToken, Task<CodexRateLimitFetchResult>> Fetch { get; init; } =
            _ => throw new InvalidOperationException("FetchAsync was not expected.");

        public Task<CodexRateLimitFetchResult> FetchAsync(CancellationToken cancellationToken) =>
            Fetch(cancellationToken);

        public Task<CodexDeviceCodeLogin> BeginDeviceCodeLoginAsync(CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            throw new InvalidOperationException("BeginDeviceCodeLoginAsync was not expected.");
        }

        public Task<CodexAuthTokens> CompleteDeviceCodeLoginAsync(
            string deviceAuthId,
            string userCode,
            CancellationToken cancellationToken)
        {
            _ = deviceAuthId;
            _ = userCode;
            _ = cancellationToken;
            throw new InvalidOperationException("CompleteDeviceCodeLoginAsync was not expected.");
        }

        public Task LogoutAsync(CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            throw new InvalidOperationException("LogoutAsync was not expected.");
        }
    }
}
