using TokenCoffee.App;
using TokenCoffee.App.Power;
using TokenCoffee.Core.Codex;
using TokenCoffee.Core.Power;
using TokenCoffee.Core.Quota;
using TokenCoffee.Core.Settings;

namespace TokenCoffee.Tests;

public sealed class AppModelSignInTests
{
    [Fact]
    public async Task CancelDuringLoginStartReturnsToNeedsSignInWithoutFailure()
    {
        var beginStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FakeCodexClient
        {
            BeginAsync = async cancellationToken =>
            {
                beginStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return Login();
            }
        };
        using var model = MakeModel(client);

        var beginTask = model.BeginCodexSignInAsync();
        await beginStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(CodexSignInStatus.StartingSignIn, model.SignInStatus);

        model.CancelCodexSignIn();
        await beginTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(CodexSignInStatus.NeedsSignIn, model.SignInStatus);
        Assert.Null(model.ActiveLogin);
        Assert.Null(model.LastQuotaErrorDate);
        Assert.Null(model.LastQuotaErrorMessage);
    }

    [Fact]
    public async Task CancelDuringLoginStartIgnoresLateStartFailure()
    {
        var beginStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var beginRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FakeCodexClient
        {
            BeginAsync = async cancellationToken =>
            {
                beginStarted.SetResult();
                await beginRelease.Task;
                Assert.True(cancellationToken.IsCancellationRequested);
                throw new InvalidOperationException("Login was not completed");
            }
        };
        using var model = MakeModel(client);

        var beginTask = model.BeginCodexSignInAsync();
        await beginStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        model.CancelCodexSignIn();
        beginRelease.SetResult();
        await beginTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(CodexSignInStatus.NeedsSignIn, model.SignInStatus);
        Assert.Null(model.ActiveLogin);
        Assert.Null(model.LastQuotaErrorDate);
        Assert.Null(model.LastQuotaErrorMessage);
    }

    [Fact]
    public async Task BeginSignInRetriesOnceAfterRestartableStartFailure()
    {
        var beginCalls = 0;
        var login = Login();
        var completeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FakeCodexClient
        {
            BeginAsync = _ =>
            {
                beginCalls++;
                if (beginCalls == 1)
                {
                    throw new InvalidOperationException("Login was not completed");
                }

                return Task.FromResult(login);
            },
            CompleteAsync = async (_, _, cancellationToken) =>
            {
                completeStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return Tokens();
            }
        };
        using var model = MakeModel(client);

        await model.BeginCodexSignInAsync();
        await completeStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(2, beginCalls);
        Assert.Equal(CodexSignInStatus.SigningIn, model.SignInStatus);
        Assert.Equal(login, model.ActiveLogin);
        Assert.Null(model.LastQuotaErrorDate);
        Assert.Null(model.LastQuotaErrorMessage);
    }

    [Fact]
    public async Task RestartableStartFailureUsesFriendlyMessageAfterRetryFails()
    {
        var beginCalls = 0;
        var client = new FakeCodexClient
        {
            BeginAsync = _ =>
            {
                beginCalls++;
                throw new InvalidOperationException("Login was not completed");
            }
        };
        using var model = MakeModel(client);

        await model.BeginCodexSignInAsync();

        Assert.Equal(2, beginCalls);
        Assert.Equal(CodexSignInStatus.Failed, model.SignInStatus);
        Assert.Null(model.ActiveLogin);
        Assert.Equal("Previous Codex sign-in was not completed. Try signing in again.", model.LastQuotaErrorMessage);
        Assert.NotNull(model.LastQuotaErrorDate);
    }

    [Fact]
    public async Task RefreshNeedsSignInDoesNotInterruptActiveLogin()
    {
        var login = Login();
        var completeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FakeCodexClient
        {
            BeginAsync = _ => Task.FromResult(login),
            CompleteAsync = async (_, _, cancellationToken) =>
            {
                completeStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return Tokens();
            },
            FetchAsync = _ => throw new CodexClientException("Codex needs ChatGPT sign-in.", needsSignIn: true)
        };
        using var model = MakeModel(client);

        await model.BeginCodexSignInAsync();
        await completeStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await model.RefreshQuotaAsync();

        Assert.Equal(CodexSignInStatus.SigningIn, model.SignInStatus);
        Assert.Equal(login, model.ActiveLogin);
        Assert.Null(model.LastQuotaErrorDate);
        Assert.Null(model.LastQuotaErrorMessage);
        Assert.False(model.IsRefreshingQuota);
    }

    [Fact]
    public async Task CancelAfterLoginCodeIsShownReturnsToNeedsSignInAndStopsCompletion()
    {
        var login = Login();
        var completeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completeRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fetchCalls = 0;
        var client = new FakeCodexClient
        {
            BeginAsync = _ => Task.FromResult(login),
            CompleteAsync = async (deviceAuthId, userCode, cancellationToken) =>
            {
                Assert.Equal("login-123", deviceAuthId);
                Assert.Equal("ABCD-1234", userCode);
                completeStarted.SetResult();
                await completeRelease.Task;
                Assert.True(cancellationToken.IsCancellationRequested);
                return Tokens();
            },
            FetchAsync = _ =>
            {
                fetchCalls++;
                return Task.FromResult(FetchResult());
            }
        };
        using var model = MakeModel(client);

        await model.BeginCodexSignInAsync();
        await completeStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(CodexSignInStatus.SigningIn, model.SignInStatus);
        Assert.Equal(login, model.ActiveLogin);

        model.CancelCodexSignIn();
        completeRelease.SetResult();
        await Task.Delay(100);

        Assert.Equal(CodexSignInStatus.NeedsSignIn, model.SignInStatus);
        Assert.Null(model.ActiveLogin);
        Assert.False(model.IsCodexSignedIn);
        Assert.Equal(0, fetchCalls);
        Assert.Null(model.LastQuotaErrorDate);
        Assert.Null(model.LastQuotaErrorMessage);
    }

    [Fact]
    public async Task LateCompletionFailureAfterCancelDoesNotOverwriteRestartedLogin()
    {
        var firstLogin = Login();
        var secondLogin = new CodexDeviceCodeLogin("login-456", new Uri("https://auth.example.test/device"), "WXYZ-6789");
        var firstCompleteStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCompleteRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCompleteStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var beginCalls = 0;
        var client = new FakeCodexClient
        {
            BeginAsync = _ =>
            {
                beginCalls++;
                return Task.FromResult(beginCalls == 1 ? firstLogin : secondLogin);
            },
            CompleteAsync = async (deviceAuthId, userCode, cancellationToken) =>
            {
                if (deviceAuthId == "login-123")
                {
                    Assert.Equal("ABCD-1234", userCode);
                    firstCompleteStarted.SetResult();
                    await firstCompleteRelease.Task;
                    Assert.True(cancellationToken.IsCancellationRequested);
                    throw new InvalidOperationException("Login was not completed");
                }

                Assert.Equal("login-456", deviceAuthId);
                Assert.Equal("WXYZ-6789", userCode);
                secondCompleteStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return Tokens();
            }
        };
        using var model = MakeModel(client);

        await model.BeginCodexSignInAsync();
        await firstCompleteStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        model.CancelCodexSignIn();
        await model.BeginCodexSignInAsync();
        await secondCompleteStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        firstCompleteRelease.SetResult();
        await Task.Delay(100);

        Assert.Equal(2, beginCalls);
        Assert.Equal(CodexSignInStatus.SigningIn, model.SignInStatus);
        Assert.Equal(secondLogin, model.ActiveLogin);
        Assert.Null(model.LastQuotaErrorDate);
        Assert.Null(model.LastQuotaErrorMessage);
    }

    [Fact]
    public async Task CompletedLoginRefreshesQuotaAndMarksSignedIn()
    {
        var login = Login();
        var completeCalls = 0;
        var fetchCalls = 0;
        var client = new FakeCodexClient
        {
            BeginAsync = _ => Task.FromResult(login),
            CompleteAsync = (deviceAuthId, userCode, _) =>
            {
                completeCalls++;
                Assert.Equal("login-123", deviceAuthId);
                Assert.Equal("ABCD-1234", userCode);
                return Task.FromResult(Tokens());
            },
            FetchAsync = _ =>
            {
                fetchCalls++;
                return Task.FromResult(FetchResult());
            }
        };
        using var model = MakeModel(client);

        await model.BeginCodexSignInAsync();
        await WaitForAsync(() => model.SignInStatus == CodexSignInStatus.SignedIn);

        Assert.Equal(1, completeCalls);
        Assert.Equal(1, fetchCalls);
        Assert.True(model.IsCodexSignedIn);
        Assert.Null(model.ActiveLogin);
        Assert.Equal(12, model.QuotaSnapshot?.Secondary?.UsedPercent);
        Assert.Null(model.LastQuotaErrorDate);
        Assert.Null(model.LastQuotaErrorMessage);
        Assert.Equal("Log out", model.AuthenticationMenuTitle);
    }

    [Fact]
    public async Task RefreshUnauthorizedReturnsToNeedsSignInWithFriendlyMessage()
    {
        var fetchCalls = 0;
        var client = new FakeCodexClient
        {
            FetchAsync = _ =>
            {
                fetchCalls++;
                return fetchCalls == 1
                    ? Task.FromResult(FetchResult())
                    : throw new CodexClientException("Codex sign-in expired.", unauthorized: true);
            }
        };
        using var model = MakeModel(client);

        await model.RefreshQuotaAsync();
        await model.RefreshQuotaAsync();

        Assert.Equal(2, fetchCalls);
        Assert.False(model.IsCodexSignedIn);
        Assert.Equal(CodexSignInStatus.NeedsSignIn, model.SignInStatus);
        Assert.Equal("Codex sign-in expired. Sign in again.", model.LastQuotaErrorMessage);
        Assert.NotNull(model.LastQuotaErrorDate);
        Assert.False(model.IsRefreshingQuota);
    }

    [Fact]
    public async Task RefreshUsageErrorWithEmptyMessageUsesFriendlyFallback()
    {
        var fetchCalls = 0;
        var client = new FakeCodexClient
        {
            FetchAsync = _ =>
            {
                fetchCalls++;
                return fetchCalls == 1
                    ? Task.FromResult(FetchResult())
                    : throw new Exception("");
            }
        };
        using var model = MakeModel(client);

        await model.RefreshQuotaAsync();
        var liveSnapshot = model.QuotaSnapshot;
        await model.RefreshQuotaAsync();

        Assert.Equal(2, fetchCalls);
        Assert.True(model.IsCodexSignedIn);
        Assert.Equal(CodexSignInStatus.SignedIn, model.SignInStatus);
        Assert.Same(liveSnapshot, model.QuotaSnapshot);
        Assert.Equal("Could not refresh Codex usage.", model.LastQuotaErrorMessage);
        Assert.NotNull(model.LastQuotaErrorDate);
        Assert.False(model.IsRefreshingQuota);
    }

    [Fact]
    public async Task AuthenticationMenuStateTracksSignedInAndLogout()
    {
        var logoutCalled = false;
        var client = new FakeCodexClient
        {
            FetchAsync = _ => Task.FromResult(FetchResult()),
            LogoutAsync = _ =>
            {
                logoutCalled = true;
                return Task.CompletedTask;
            }
        };
        using var model = MakeModel(client);

        await model.RefreshQuotaAsync();

        Assert.True(model.IsCodexSignedIn);
        Assert.False(model.IsLoginFlowActive);
        Assert.Equal("Log out", model.AuthenticationMenuTitle);
        Assert.True(model.CanPerformAuthenticationMenuAction);

        await model.PerformAuthenticationMenuActionAsync();

        Assert.True(logoutCalled);
        Assert.False(model.IsCodexSignedIn);
        Assert.Equal(CodexSignInStatus.NeedsSignIn, model.SignInStatus);
        Assert.Equal("Log in", model.AuthenticationMenuTitle);
    }

    [Fact]
    public async Task AuthenticationMenuActionIsDisabledDuringLoginFlow()
    {
        var login = Login();
        var completeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FakeCodexClient
        {
            BeginAsync = _ => Task.FromResult(login),
            CompleteAsync = async (_, _, cancellationToken) =>
            {
                completeStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return Tokens();
            }
        };
        using var model = MakeModel(client);

        await model.BeginCodexSignInAsync();
        await completeStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.True(model.IsLoginFlowActive);
        Assert.Equal("Log in", model.AuthenticationMenuTitle);
        Assert.False(model.CanPerformAuthenticationMenuAction);
        Assert.False(model.CanToggleDemoMode);

        await model.ToggleDemoModeAsync();

        Assert.False(model.IsDemoMode);
        Assert.Equal(CodexSignInStatus.SigningIn, model.SignInStatus);
    }

    [Fact]
    public void AuthenticationMenuActionIsDisabledInDemoMode()
    {
        using var model = MakeModel(new FakeCodexClient(), new AppRuntimeOptions(true, false, false, AppThemeMode.System, null));

        Assert.True(model.IsDemoMode);
        Assert.Equal("Log in", model.AuthenticationMenuTitle);
        Assert.False(model.CanPerformAuthenticationMenuAction);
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

    private static CodexDeviceCodeLogin Login() =>
        new("login-123", new Uri("https://auth.example.test/device"), "ABCD-1234");

    private static CodexAuthTokens Tokens() =>
        new("id-token", "access-token", "refresh-token", DateTimeOffset.Now);

    private static CodexRateLimitFetchResult FetchResult()
    {
        var now = DateTimeOffset.Now;
        var reset = now.AddDays(3);
        var snapshot = new RateLimitSnapshot(
            "codex",
            "Codex",
            new RateLimitWindow(5, 300, now.AddHours(1).ToUnixTimeSeconds()),
            new RateLimitWindow(12, 10_080, reset.ToUnixTimeSeconds()),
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
        public Func<CancellationToken, Task<CodexRateLimitFetchResult>> FetchAsync { get; init; } =
            _ => throw new InvalidOperationException("FetchAsync was not expected.");

        public Func<CancellationToken, Task<CodexDeviceCodeLogin>> BeginAsync { get; init; } =
            _ => throw new InvalidOperationException("BeginDeviceCodeLoginAsync was not expected.");

        public Func<string, string, CancellationToken, Task<CodexAuthTokens>> CompleteAsync { get; init; } =
            (_, _, _) => throw new InvalidOperationException("CompleteDeviceCodeLoginAsync was not expected.");

        public Func<CancellationToken, Task> LogoutAsync { get; init; } =
            _ => throw new InvalidOperationException("LogoutAsync was not expected.");

        Task<CodexRateLimitFetchResult> ICodexClient.FetchAsync(CancellationToken cancellationToken) =>
            FetchAsync(cancellationToken);

        Task<CodexDeviceCodeLogin> ICodexClient.BeginDeviceCodeLoginAsync(CancellationToken cancellationToken) =>
            BeginAsync(cancellationToken);

        Task<CodexAuthTokens> ICodexClient.CompleteDeviceCodeLoginAsync(
            string deviceAuthId,
            string userCode,
            CancellationToken cancellationToken) =>
            CompleteAsync(deviceAuthId, userCode, cancellationToken);

        Task ICodexClient.LogoutAsync(CancellationToken cancellationToken) =>
            LogoutAsync(cancellationToken);
    }
}
