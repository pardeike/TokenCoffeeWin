using System.ComponentModel;
using System.Runtime.CompilerServices;
using TokenCoffee.App.Power;
using TokenCoffee.Core.Codex;
using TokenCoffee.Core.Power;
using TokenCoffee.Core.Quota;
using TokenCoffee.Core.Settings;

namespace TokenCoffee.App;

public enum CodexSignInStatus
{
    Unknown,
    NeedsSignIn,
    StartingSignIn,
    SigningIn,
    SignedIn,
    Failed
}

public sealed class AppModel : INotifyPropertyChanged, IDisposable
{
    private readonly ICodexClient quotaClient;
    private readonly QuotaSampleStore sampleStore;
    private readonly IPowerController powerController;
    private readonly AppSettingsStore appSettingsStore;
    private readonly IUiDispatcher uiDispatcher;
    private readonly AppRuntimeOptions options;
    private bool isDemoMode;
    private bool hasStartedLiveRuntime;
    private CancellationTokenSource? loginCancellation;
    private PeriodicTimer? refreshTimer;
    private Task? refreshLoopTask;
    private PowerSessionMode powerMode;
    private string? powerErrorMessage;
    private RateLimitSnapshot? quotaSnapshot;
    private IReadOnlyList<QuotaSample> quotaSamples = [];
    private IReadOnlyList<QuotaSample> graphSamples = [];
    private QuotaProjection projection = QuotaProjectionEngine.Make(null, []);
    private DateTimeOffset? lastQuotaRefresh;
    private DateTimeOffset? lastQuotaErrorDate;
    private string? lastQuotaErrorMessage;
    private bool isRefreshingQuota;
    private string quotaSyncStatus = "local";
    private CodexSignInStatus signInStatus = CodexSignInStatus.Unknown;
    private CodexDeviceCodeLogin? activeLogin;
    private AppModelLiveState? liveStateBeforeDemoMode;

    public AppModel(
        ICodexClient quotaClient,
        QuotaSampleStore sampleStore,
        IPowerController powerController,
        AppSettingsStore appSettingsStore,
        AppRuntimeOptions options,
        IUiDispatcher? uiDispatcher = null)
    {
        this.quotaClient = quotaClient;
        this.sampleStore = sampleStore;
        this.powerController = powerController;
        this.appSettingsStore = appSettingsStore;
        this.options = options;
        isDemoMode = options.DemoMode;
        this.uiDispatcher = uiDispatcher ?? AvaloniaUiDispatcher.Instance;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public PowerSessionMode PowerMode
    {
        get => powerMode;
        private set => SetField(ref powerMode, value);
    }

    public string? PowerErrorMessage
    {
        get => powerErrorMessage;
        private set => SetField(ref powerErrorMessage, value);
    }

    public RateLimitSnapshot? QuotaSnapshot
    {
        get => quotaSnapshot;
        private set => SetField(ref quotaSnapshot, value);
    }

    public IReadOnlyList<QuotaSample> QuotaSamples
    {
        get => quotaSamples;
        private set => SetField(ref quotaSamples, value);
    }

    public IReadOnlyList<QuotaSample> GraphSamples
    {
        get => graphSamples;
        private set => SetField(ref graphSamples, value);
    }

    public QuotaProjection Projection
    {
        get => projection;
        private set => SetField(ref projection, value);
    }

    public DateTimeOffset? LastQuotaRefresh
    {
        get => lastQuotaRefresh;
        private set => SetField(ref lastQuotaRefresh, value);
    }

    public DateTimeOffset? LastQuotaErrorDate
    {
        get => lastQuotaErrorDate;
        private set => SetField(ref lastQuotaErrorDate, value);
    }

    public string? LastQuotaErrorMessage
    {
        get => lastQuotaErrorMessage;
        private set => SetField(ref lastQuotaErrorMessage, value);
    }

    public bool IsRefreshingQuota
    {
        get => isRefreshingQuota;
        private set => SetField(ref isRefreshingQuota, value);
    }

    public string QuotaSyncStatus
    {
        get => quotaSyncStatus;
        private set => SetField(ref quotaSyncStatus, value);
    }

    public CodexSignInStatus SignInStatus
    {
        get => signInStatus;
        private set
        {
            if (!SetField(ref signInStatus, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsCodexSignedIn));
            OnPropertyChanged(nameof(IsLoginFlowActive));
            OnPropertyChanged(nameof(AuthenticationMenuTitle));
            OnPropertyChanged(nameof(CanPerformAuthenticationMenuAction));
            OnPropertyChanged(nameof(CanToggleDemoMode));
        }
    }

    public CodexDeviceCodeLogin? ActiveLogin
    {
        get => activeLogin;
        private set => SetField(ref activeLogin, value);
    }

    public DateTimeOffset ReferenceDate =>
        IsDemoMode && options.EvidenceMode ? DemoQuotaData.ReferenceDate(deterministic: true) : DateTimeOffset.Now;

    public bool IsDemoMode => isDemoMode;

    public bool IsCodexSignedIn => !IsDemoMode && SignInStatus == CodexSignInStatus.SignedIn;

    public bool IsLoginFlowActive => IsLoginFlowActiveStatus(SignInStatus);

    public string AuthenticationMenuTitle => IsCodexSignedIn ? "Log out" : "Log in";

    public bool CanPerformAuthenticationMenuAction => !IsDemoMode && !IsLoginFlowActive;

    public bool CanToggleDemoMode => !IsLoginFlowActive;

    public string DemoModeMenuTitle => IsDemoMode ? "Disable Demo Mode" : "Enable Demo Mode";

    public async Task StartAsync()
    {
        if (IsDemoMode)
        {
            await ApplyDemoAsync().ConfigureAwait(false);
            return;
        }

        await StartLiveRuntimeAsync().ConfigureAwait(false);
    }

    private async Task StartLiveRuntimeAsync()
    {
        if (hasStartedLiveRuntime)
        {
            return;
        }

        hasStartedLiveRuntime = true;
        var settings = await appSettingsStore.LoadAsync().ConfigureAwait(false);
        await OnUiAsync(() => PowerMode = settings.PreferredPowerMode).ConfigureAwait(false);
        ApplyPowerMode();
        QuotaSamples = await sampleStore.LoadAsync().ConfigureAwait(false);
        UpdateDerivedDisplay(DateTimeOffset.Now);
        await RefreshQuotaAsync().ConfigureAwait(false);
        StartRefreshLoop();
    }

    public void SetPowerMode(PowerSessionMode mode)
    {
        if (PowerMode == mode)
        {
            return;
        }

        PowerMode = mode;
        if (!IsDemoMode)
        {
            _ = SavePreferredPowerModeAsync(mode);
        }

        ApplyPowerMode();
    }

    public void SetPanelVisible(bool visible)
    {
        if (visible && ShouldRefreshQuotaOnPanelOpen(DateTimeOffset.Now))
        {
            _ = RefreshQuotaAsync();
        }
    }

    public bool ShouldRefreshQuotaOnPanelOpen(DateTimeOffset now)
    {
        if (IsDemoMode || IsRefreshingQuota)
        {
            return false;
        }

        return LastQuotaRefresh is null || now - LastQuotaRefresh.Value >= TimeSpan.FromSeconds(60);
    }

    public byte[] ForecastDiagnosticsData(DateTimeOffset? generatedAt = null)
    {
        return QuotaForecastDiagnosticExporter.MakeDiagnosticsData(
            QuotaSnapshot,
            QuotaSamples,
            ReferenceDate,
            QuotaSyncStatus,
            generatedAt);
    }

    private void ApplyPowerMode()
    {
        try
        {
            powerController.Apply(PowerMode);
            PowerErrorMessage = null;
        }
        catch (Exception error)
        {
            PowerErrorMessage = error.Message;
        }
    }

    private async Task SavePreferredPowerModeAsync(PowerSessionMode mode)
    {
        try
        {
            var settings = await appSettingsStore.LoadAsync().ConfigureAwait(false);
            await appSettingsStore.SaveAsync(settings with { PreferredPowerMode = mode }).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            await OnUiAsync(() => PowerErrorMessage = error.Message).ConfigureAwait(false);
        }
    }

    public async Task RefreshQuotaAsync()
    {
        if (IsDemoMode || IsRefreshingQuota)
        {
            return;
        }

        IsRefreshingQuota = true;
        try
        {
            var result = await quotaClient.FetchAsync().ConfigureAwait(false);
            var snapshot = result.Response.CodexSnapshot;
            var capturedAt = DateTimeOffset.Now;
            var samples = await sampleStore.LoadAsync(now: capturedAt).ConfigureAwait(false);
            if (QuotaSample.FromSnapshot(snapshot, capturedAt) is { } sample)
            {
                samples = await sampleStore.MergeAsync([sample], now: capturedAt).ConfigureAwait(false);
            }

            if (IsDemoMode)
            {
                return;
            }

            await OnUiAsync(() =>
            {
                if (IsDemoMode)
                {
                    return;
                }

                QuotaSnapshot = snapshot;
                QuotaSamples = samples;
                LastQuotaRefresh = capturedAt;
                LastQuotaErrorDate = null;
                LastQuotaErrorMessage = null;
                SignInStatus = CodexSignInStatus.SignedIn;
                QuotaSyncStatus = "local";
                UpdateDerivedDisplay(capturedAt);
                IsRefreshingQuota = false;
            }).ConfigureAwait(false);
        }
        catch (CodexClientException error) when (error.NeedsSignIn || error.Unauthorized)
        {
            await OnUiAsync(() =>
            {
                if (IsDemoMode)
                {
                    return;
                }

                if (!IsLoginFlowActiveStatus(SignInStatus))
                {
                    ActiveLogin = null;
                    SignInStatus = CodexSignInStatus.NeedsSignIn;
                }

                LastQuotaErrorDate = error.Unauthorized ? DateTimeOffset.Now : null;
                LastQuotaErrorMessage = error.Unauthorized ? "Codex sign-in expired. Sign in again." : null;
                IsRefreshingQuota = false;
            }).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            await OnUiAsync(() =>
            {
                if (IsDemoMode)
                {
                    return;
                }

                LastQuotaErrorDate = DateTimeOffset.Now;
                LastQuotaErrorMessage = UsageErrorMessage(error);
                IsRefreshingQuota = false;
            }).ConfigureAwait(false);
        }
    }

    public async Task BeginCodexSignInAsync()
    {
        if (IsDemoMode || IsLoginFlowActive)
        {
            return;
        }

        CancelLogin();
        SignInStatus = CodexSignInStatus.StartingSignIn;
        LastQuotaErrorDate = null;
        LastQuotaErrorMessage = null;
        loginCancellation = new CancellationTokenSource();

        try
        {
            var (login, cancellationToken) = await BeginDeviceCodeLoginWithOneRestartAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await OnUiAsync(() =>
            {
                if (IsDemoMode)
                {
                    return;
                }

                ActiveLogin = login;
                SignInStatus = CodexSignInStatus.SigningIn;
            }).ConfigureAwait(false);

            _ = CompleteLoginAsync(login, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await OnUiAsync(() =>
            {
                ActiveLogin = null;
                if (IsLoginFlowActiveStatus(SignInStatus))
                {
                    SignInStatus = CodexSignInStatus.NeedsSignIn;
                }
            }).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            var message = LoginErrorMessage(error);
            await OnUiAsync(() =>
            {
                ActiveLogin = null;
                SignInStatus = CodexSignInStatus.Failed;
                LastQuotaErrorDate = DateTimeOffset.Now;
                LastQuotaErrorMessage = message;
            }).ConfigureAwait(false);
        }
    }

    public void CancelCodexSignIn()
    {
        CancelLogin();
        ActiveLogin = null;
        SignInStatus = CodexSignInStatus.NeedsSignIn;
    }

    public async Task LogoutCodexAsync()
    {
        CancelLogin();
        await quotaClient.LogoutAsync().ConfigureAwait(false);
        await OnUiAsync(() =>
        {
            ActiveLogin = null;
            QuotaSnapshot = null;
            SignInStatus = CodexSignInStatus.NeedsSignIn;
            LastQuotaErrorDate = null;
            LastQuotaErrorMessage = null;
            UpdateDerivedDisplay(DateTimeOffset.Now);
        }).ConfigureAwait(false);
    }

    public Task PerformAuthenticationMenuActionAsync() =>
        IsCodexSignedIn ? LogoutCodexAsync() : BeginCodexSignInAsync();

    public Task ToggleDemoModeAsync() =>
        IsDemoMode ? DisableDemoModeAsync() : CanToggleDemoMode ? EnableDemoModeAsync() : Task.CompletedTask;

    public void Dispose()
    {
        refreshTimer?.Dispose();
        loginCancellation?.Cancel();
        loginCancellation?.Dispose();
        powerController.Apply(PowerSessionMode.Off);
        powerController.Dispose();
    }

    private async Task ApplyDemoAsync()
    {
        var filePath = Path.Combine(AppContext.BaseDirectory, "Resources", "DemoQuotaData.json");
        var data = await DemoQuotaData.LoadAsync(filePath).ConfigureAwait(false);
        var scenario = data.MakeScenario(DemoQuotaData.ReferenceDate(options.EvidenceMode));
        await OnUiAsync(() =>
        {
            QuotaSnapshot = scenario.Snapshot;
            QuotaSamples = scenario.Samples;
            LastQuotaRefresh = scenario.Now;
            LastQuotaErrorDate = null;
            LastQuotaErrorMessage = null;
            IsRefreshingQuota = false;
            QuotaSyncStatus = "local";
            SignInStatus = CodexSignInStatus.SignedIn;
            UpdateDerivedDisplay(scenario.Now);
        }).ConfigureAwait(false);
    }

    private async Task CompleteLoginAsync(CodexDeviceCodeLogin login, CancellationToken cancellationToken)
    {
        if (login.LoginId is null || login.UserCode is null)
        {
            return;
        }

        try
        {
            await quotaClient.CompleteDeviceCodeLoginAsync(login.LoginId, login.UserCode, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await OnUiAsync(() =>
            {
                if (IsDemoMode)
                {
                    return;
                }

                ActiveLogin = null;
                SignInStatus = CodexSignInStatus.Unknown;
            }).ConfigureAwait(false);
            await RefreshQuotaAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error) when (IsCancellationError(cancellationToken, error))
        {
        }
        catch (Exception error)
        {
            var message = LoginErrorMessage(error);
            await OnUiAsync(() =>
            {
                if (IsDemoMode)
                {
                    return;
                }

                ActiveLogin = null;
                SignInStatus = CodexSignInStatus.Failed;
                LastQuotaErrorDate = DateTimeOffset.Now;
                LastQuotaErrorMessage = message;
            }).ConfigureAwait(false);
        }
    }

    private void StartRefreshLoop()
    {
        refreshTimer = new PeriodicTimer(TimeSpan.FromSeconds(60));
        refreshLoopTask = Task.Run(async () =>
        {
            while (refreshTimer is not null && await refreshTimer.WaitForNextTickAsync().ConfigureAwait(false))
            {
                await RefreshQuotaAsync().ConfigureAwait(false);
            }
        });
    }

    private void CancelLogin()
    {
        loginCancellation?.Cancel();
        loginCancellation?.Dispose();
        loginCancellation = null;
    }

    private void UpdateDerivedDisplay(DateTimeOffset now)
    {
        Projection = QuotaProjectionEngine.Make(QuotaSnapshot, QuotaSamples, now);
        GraphSamples = DisplayGraphSamples(QuotaSnapshot, QuotaSamples, now);
    }

    private async Task EnableDemoModeAsync()
    {
        if (IsDemoMode)
        {
            return;
        }

        liveStateBeforeDemoMode = new AppModelLiveState(
            PowerErrorMessage,
            QuotaSnapshot,
            QuotaSamples,
            Projection,
            GraphSamples,
            LastQuotaRefresh,
            LastQuotaErrorDate,
            LastQuotaErrorMessage,
            QuotaSyncStatus,
            SignInStatus,
            ActiveLogin);
        SetDemoMode(true);
        await ApplyDemoAsync().ConfigureAwait(false);
    }

    private async Task DisableDemoModeAsync()
    {
        if (!IsDemoMode)
        {
            return;
        }

        SetDemoMode(false);
        if (liveStateBeforeDemoMode is { } liveState)
        {
            await OnUiAsync(() =>
            {
                PowerErrorMessage = liveState.PowerErrorMessage;
                QuotaSnapshot = liveState.QuotaSnapshot;
                QuotaSamples = liveState.QuotaSamples;
                Projection = liveState.Projection;
                GraphSamples = liveState.GraphSamples;
                LastQuotaRefresh = liveState.LastQuotaRefresh;
                LastQuotaErrorDate = liveState.LastQuotaErrorDate;
                LastQuotaErrorMessage = liveState.LastQuotaErrorMessage;
                QuotaSyncStatus = liveState.QuotaSyncStatus;
                SignInStatus = liveState.SignInStatus;
                ActiveLogin = liveState.ActiveLogin;
                IsRefreshingQuota = false;
            }).ConfigureAwait(false);
            liveStateBeforeDemoMode = null;
            if (hasStartedLiveRuntime)
            {
                _ = RefreshQuotaAsync();
            }

            return;
        }

        await StartLiveRuntimeAsync().ConfigureAwait(false);
    }

    private static IReadOnlyList<QuotaSample> DisplayGraphSamples(
        RateLimitSnapshot? snapshot,
        IReadOnlyList<QuotaSample> samples,
        DateTimeOffset now)
    {
        if (snapshot?.Secondary?.ResetDate is null || snapshot.Secondary.WindowDurationMins is null)
        {
            return [];
        }

        var resetDate = snapshot.Secondary.ResetDate.Value;
        var startDate = resetDate.AddMinutes(-snapshot.Secondary.WindowDurationMins.Value);
        var limitId = snapshot.LimitId ?? "codex";
        var displaySamples = samples
            .Where(sample => sample.LimitId == limitId && sample.CapturedAt >= startDate && sample.CapturedAt <= now)
            .OrderBy(sample => sample.CapturedAt)
            .ToArray();
        return displaySamples.Length <= 480 ? displaySamples : Sample(displaySamples, 480);
    }

    private static IReadOnlyList<QuotaSample> Sample(IReadOnlyList<QuotaSample> samples, int maximumPointCount)
    {
        var lastIndex = samples.Count - 1;
        var step = (double)lastIndex / (maximumPointCount - 1);
        var result = new List<QuotaSample>(maximumPointCount);
        var previousIndex = -1;
        for (var outputIndex = 0; outputIndex < maximumPointCount; outputIndex++)
        {
            var sourceIndex = Math.Min(lastIndex, (int)Math.Round(outputIndex * step));
            if (sourceIndex == previousIndex)
            {
                continue;
            }

            result.Add(samples[sourceIndex]);
            previousIndex = sourceIndex;
        }

        if (result[^1] != samples[^1])
        {
            result[^1] = samples[^1];
        }

        return result;
    }

    private async Task<(CodexDeviceCodeLogin Login, CancellationToken CancellationToken)> BeginDeviceCodeLoginWithOneRestartAsync()
    {
        var cancellationToken = loginCancellation?.Token ?? CancellationToken.None;
        try
        {
            return (await quotaClient.BeginDeviceCodeLoginAsync(cancellationToken).ConfigureAwait(false), cancellationToken);
        }
        catch (Exception error) when (IsCancellationError(cancellationToken, error))
        {
            throw new OperationCanceledException("Codex sign-in was cancelled.", error, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsRestartableLoginStartFailure(error))
        {
            CancelLogin();
            loginCancellation = new CancellationTokenSource();
            cancellationToken = loginCancellation.Token;
            try
            {
                return (await quotaClient.BeginDeviceCodeLoginAsync(cancellationToken).ConfigureAwait(false), cancellationToken);
            }
            catch (Exception retryError) when (IsCancellationError(cancellationToken, retryError))
            {
                throw new OperationCanceledException("Codex sign-in was cancelled.", retryError, cancellationToken);
            }
        }
    }

    private Task OnUiAsync(Action action) => uiDispatcher.InvokeAsync(action);

    private void SetDemoMode(bool value)
    {
        if (isDemoMode == value)
        {
            return;
        }

        isDemoMode = value;
        OnPropertyChanged(nameof(IsDemoMode));
        OnPropertyChanged(nameof(ReferenceDate));
        OnPropertyChanged(nameof(IsCodexSignedIn));
        OnPropertyChanged(nameof(AuthenticationMenuTitle));
        OnPropertyChanged(nameof(CanPerformAuthenticationMenuAction));
        OnPropertyChanged(nameof(CanToggleDemoMode));
        OnPropertyChanged(nameof(DemoModeMenuTitle));
    }

    private static bool IsLoginFlowActiveStatus(CodexSignInStatus status) =>
        status is CodexSignInStatus.StartingSignIn or CodexSignInStatus.SigningIn;

    private static bool IsRestartableLoginStartFailure(Exception error) =>
        error.Message.Contains("Login was not completed", StringComparison.OrdinalIgnoreCase);

    private static bool IsCancellationError(CancellationToken cancellationToken, Exception error) =>
        cancellationToken.IsCancellationRequested
        || error is OperationCanceledException
        || error.InnerException is not null && IsCancellationError(cancellationToken, error.InnerException);

    private static string LoginErrorMessage(Exception error) =>
        IsRestartableLoginStartFailure(error)
            ? "Previous Codex sign-in was not completed. Try signing in again."
            : string.IsNullOrWhiteSpace(error.Message) ? "Codex sign-in failed." : error.Message;

    private static string UsageErrorMessage(Exception error) =>
        string.IsNullOrWhiteSpace(error.Message) ? "Could not refresh Codex usage." : error.Message;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

sealed record AppModelLiveState(
    string? PowerErrorMessage,
    RateLimitSnapshot? QuotaSnapshot,
    IReadOnlyList<QuotaSample> QuotaSamples,
    QuotaProjection Projection,
    IReadOnlyList<QuotaSample> GraphSamples,
    DateTimeOffset? LastQuotaRefresh,
    DateTimeOffset? LastQuotaErrorDate,
    string? LastQuotaErrorMessage,
    string QuotaSyncStatus,
    CodexSignInStatus SignInStatus,
    CodexDeviceCodeLogin? ActiveLogin);
