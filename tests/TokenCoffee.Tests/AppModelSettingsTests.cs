using TokenCoffee.App;
using TokenCoffee.App.Power;
using TokenCoffee.Core.Codex;
using TokenCoffee.Core.Power;
using TokenCoffee.Core.Quota;
using TokenCoffee.Core.Settings;

namespace TokenCoffee.Tests;

public sealed class AppModelSettingsTests
{
    [Fact]
    public async Task StartLoadsPreferredPowerModeAndAppliesIt()
    {
        var directory = TemporaryDirectory();
        var settingsPath = Path.Combine(directory, "settings.json");
        await new AppSettingsStore(settingsPath).SaveAsync(new AppSettings(PowerSessionMode.KeepAwakeDisplay));
        var powerController = new RecordingPowerController();
        using var model = MakeModel(
            new FakeCodexClient
            {
                Fetch = _ => throw new CodexClientException("Codex needs ChatGPT sign-in.", needsSignIn: true)
            },
            powerController,
            directory);

        await model.StartAsync();

        Assert.Equal(PowerSessionMode.KeepAwakeDisplay, model.PowerMode);
        Assert.Equal(PowerSessionMode.KeepAwakeDisplay, powerController.AppliedModes[0]);
        Assert.Equal(CodexSignInStatus.NeedsSignIn, model.SignInStatus);
    }

    [Fact]
    public async Task SetPowerModePersistsPreferredPowerMode()
    {
        var directory = TemporaryDirectory();
        var settingsPath = Path.Combine(directory, "settings.json");
        var powerController = new RecordingPowerController();
        using var model = MakeModel(new FakeCodexClient(), powerController, directory);

        model.SetPowerMode(PowerSessionMode.KeepAwake);
        var settings = await WaitForSettingsAsync(settingsPath, PowerSessionMode.KeepAwake);

        Assert.Equal(PowerSessionMode.KeepAwake, model.PowerMode);
        Assert.Equal(PowerSessionMode.KeepAwake, settings.PreferredPowerMode);
        Assert.Equal(PowerSessionMode.KeepAwake, powerController.AppliedModes[0]);
    }

    [Fact]
    public async Task SetPowerModePreservesStoredPanelPosition()
    {
        var directory = TemporaryDirectory();
        var settingsPath = Path.Combine(directory, "settings.json");
        var panelPosition = new AppWindowPosition(320, 480);
        await new AppSettingsStore(settingsPath).SaveAsync(new AppSettings(PowerSessionMode.Off, panelPosition));
        using var model = MakeModel(new FakeCodexClient(), directory: directory);

        model.SetPowerMode(PowerSessionMode.KeepAwakeDisplay);
        var settings = await WaitForSettingsAsync(settingsPath, PowerSessionMode.KeepAwakeDisplay);

        Assert.Equal(panelPosition, settings.PanelPosition);
    }

    [Fact]
    public async Task OpeningPanelRefreshesQuotaWhenNoRecentRefreshExists()
    {
        var fetchStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FakeCodexClient
        {
            Fetch = _ =>
            {
                fetchStarted.SetResult();
                return Task.FromResult(FetchResult(31, 14));
            }
        };
        using var model = MakeModel(client);

        model.SetPanelVisible(true);
        await fetchStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await WaitForAsync(() => model.SignInStatus == CodexSignInStatus.SignedIn);

        Assert.Equal(1, client.FetchCalls);
        Assert.Equal(31, model.QuotaSnapshot?.Secondary?.UsedPercent);
    }

    [Fact]
    public async Task OpeningPanelDoesNotRefreshQuotaWhenRefreshIsRecent()
    {
        var client = new FakeCodexClient
        {
            Fetch = _ => Task.FromResult(FetchResult(22, 8))
        };
        using var model = MakeModel(client);

        await model.RefreshQuotaAsync();
        model.SetPanelVisible(true);
        await Task.Delay(100);

        Assert.Equal(1, client.FetchCalls);
        Assert.False(model.ShouldRefreshQuotaOnPanelOpen(DateTimeOffset.Now));
    }

    private static AppModel MakeModel(
        FakeCodexClient client,
        RecordingPowerController? powerController = null,
        string? directory = null,
        AppRuntimeOptions? options = null)
    {
        directory ??= TemporaryDirectory();
        return new AppModel(
            client,
            new QuotaSampleStore(Path.Combine(directory, "quota-samples.jsonl")),
            powerController ?? new RecordingPowerController(),
            new AppSettingsStore(Path.Combine(directory, "settings.json")),
            options ?? new AppRuntimeOptions(false, false, false, AppThemeMode.System, null),
            new ImmediateUiDispatcher());
    }

    private static async Task<AppSettings> WaitForSettingsAsync(string settingsPath, PowerSessionMode expectedMode)
    {
        var store = new AppSettingsStore(settingsPath);
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                var settings = await store.LoadAsync();
                if (settings.PreferredPowerMode == expectedMode)
                {
                    return settings;
                }
            }
            catch (IOException)
            {
            }

            await Task.Delay(25);
        }

        return await store.LoadAsync();
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }
    }

    private static string TemporaryDirectory() =>
        Path.Combine(Path.GetTempPath(), "TokenCoffeeWinTests", Guid.NewGuid().ToString("N"));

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

    private sealed class RecordingPowerController : IPowerController
    {
        public List<PowerSessionMode> AppliedModes { get; } = [];

        public void Apply(PowerSessionMode mode) =>
            AppliedModes.Add(mode);

        public void Dispose()
        {
        }
    }

    private sealed class FakeCodexClient : ICodexClient
    {
        public int FetchCalls { get; private set; }

        public Func<CancellationToken, Task<CodexRateLimitFetchResult>> Fetch { get; init; } =
            _ => throw new InvalidOperationException("FetchAsync was not expected.");

        public Task<CodexRateLimitFetchResult> FetchAsync(CancellationToken cancellationToken)
        {
            FetchCalls++;
            return Fetch(cancellationToken);
        }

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
