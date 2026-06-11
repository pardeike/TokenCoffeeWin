using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using TokenCoffee.App.Power;
using TokenCoffee.Core.Codex;
using TokenCoffee.Core.Quota;
using TokenCoffee.Core.Settings;

namespace TokenCoffee.App;

public sealed class App : Application
{
    private MainWindow? window;
    private AboutWindow? aboutWindow;
    private TrayIcon? trayIcon;
    private AppModel? model;
    private AppSettingsStore? appSettingsStore;
    private AppWindowPosition? savedPanelPosition;
    private NativeMenuItem? openCloseMenuItem;
    private NativeMenuItem? authenticationMenuItem;
    private NativeMenuItem? demoModeMenuItem;

    public override void Initialize()
    {
        RequestedThemeVariant = AppRuntimeOptions.Current.ThemeMode switch
        {
            AppThemeMode.Dark => ThemeVariant.Dark,
            AppThemeMode.Light => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };
        Styles.Add(new FluentTheme());
    }

    public override async void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            appSettingsStore = AppSettingsStore.Default();
            var startupSettings = await appSettingsStore.LoadAsync();
            savedPanelPosition = startupSettings.PanelPosition;
            model = new AppModel(
                CreateCodexClient(AppRuntimeOptions.Current),
                QuotaSampleStore.Default(),
                PowerControllerFactory.Create(),
                appSettingsStore,
                AppRuntimeOptions.Current);

            var menuActions = new PanelMenuActions(
                ShowAbout,
                ClosePanel,
                () => _ = model.PerformAuthenticationMenuActionAsync(),
                () => _ = ExportDiagnosticsToDefaultPathAsync(model),
                () => _ = model.ToggleDemoModeAsync(),
                () => desktop.Shutdown());
            window = new MainWindow(model, menuActions);
            desktop.MainWindow = window;
            desktop.Exit += (_, _) =>
            {
                SavePanelPosition();
                model.Dispose();
            };
            model.PropertyChanged += (_, _) => Dispatcher.UIThread.Post(UpdateTrayState);
            await model.StartAsync();

            if (AppRuntimeOptions.Current.ExportDiagnosticsPath is { } diagnosticsPath)
            {
                await WriteDiagnosticsAsync(model, diagnosticsPath);
                desktop.Shutdown();
                return;
            }

            if (OperatingSystem.IsWindows())
            {
                CreateTray(desktop, model);
                window.ShowInTaskbar = false;
                if (AppRuntimeOptions.Current.OpenPanel)
                {
                    ShowPanel();
                }
            }
            else
            {
                window.Show();
                model.SetPanelVisible(true);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static ICodexClient CreateCodexClient(AppRuntimeOptions options)
    {
#if DEBUG
        if (options.MockCodexAuth)
        {
            return new MockCodexClient();
        }
#else
        _ = options;
#endif
        return new CodexNativeClient();
    }

    private void CreateTray(IClassicDesktopStyleApplicationLifetime desktop, AppModel model)
    {
        var menu = new NativeMenu();
        openCloseMenuItem = new NativeMenuItem("Open") { Command = new RelayCommand(TogglePanel) };
        authenticationMenuItem = new NativeMenuItem(model.AuthenticationMenuTitle)
        {
            Command = new RelayCommand(() => _ = model.PerformAuthenticationMenuActionAsync())
        };
        demoModeMenuItem = new NativeMenuItem(model.DemoModeMenuTitle)
        {
            Command = new RelayCommand(() => _ = model.ToggleDemoModeAsync())
        };

        menu.Items.Add(openCloseMenuItem);
        menu.Items.Add(new NativeMenuItem("About") { Command = new RelayCommand(ShowAbout) });
        menu.Items.Add(new NativeMenuItem("Export Forecast Diagnostics")
        {
            Command = new RelayCommand(() => _ = ExportDiagnosticsToDefaultPathAsync(model))
        });
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(authenticationMenuItem);
        menu.Items.Add(demoModeMenuItem);

        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(new NativeMenuItem("Quit Token Coffee") { Command = new RelayCommand(() => desktop.Shutdown()) });

        trayIcon = new TrayIcon
        {
            ToolTipText = "Token Coffee",
            Command = new RelayCommand(TogglePanel),
            Menu = menu,
            IsVisible = true
        };
        TrayIcon.SetIcons(this, new TrayIcons { trayIcon });
        UpdateTrayState();
    }

    private static async Task WriteDiagnosticsAsync(AppModel model, string diagnosticsPath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(diagnosticsPath));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllBytesAsync(diagnosticsPath, model.ForecastDiagnosticsData());
    }

    private static Task ExportDiagnosticsToDefaultPathAsync(AppModel model) =>
        WriteDiagnosticsAsync(model, DiagnosticsExportPaths.DefaultForecastDiagnosticsPath(DateTimeOffset.Now));

    private void ShowAbout()
    {
        if (aboutWindow is null)
        {
            aboutWindow = new AboutWindow();
            aboutWindow.Closed += (_, _) => aboutWindow = null;
        }

        if (window is { IsVisible: true } owner && aboutWindow.Owner is null)
        {
            aboutWindow.Show(owner);
        }
        else if (!aboutWindow.IsVisible)
        {
            aboutWindow.Show();
        }

        aboutWindow.Activate();
    }

    private void TogglePanel()
    {
        if (window is null)
        {
            return;
        }

        if (window.IsVisible)
        {
            ClosePanel();
        }
        else
        {
            ShowPanel();
        }
    }

    private void ClosePanel()
    {
        if (window is null)
        {
            return;
        }

        SavePanelPosition();
        window.Hide();
        model?.SetPanelVisible(false);
        UpdateTrayState();
    }

    private void ShowPanel()
    {
        if (window is null)
        {
            return;
        }

        var position = savedPanelPosition is { } saved
            ? new PixelPoint(saved.X, saved.Y)
            : (PixelPoint?)null;
        window.ShowNearTray(position);
        model?.SetPanelVisible(true);
        UpdateTrayState();
    }

    private void SavePanelPosition()
    {
        if (!OperatingSystem.IsWindows() || window is not { IsVisible: true } visibleWindow || appSettingsStore is null)
        {
            return;
        }

        var position = visibleWindow.Position;
        savedPanelPosition = new AppWindowPosition(position.X, position.Y);
        try
        {
            var settings = appSettingsStore.LoadAsync().GetAwaiter().GetResult();
            appSettingsStore.SaveAsync(settings with { PanelPosition = savedPanelPosition }).GetAwaiter().GetResult();
        }
        catch
        {
        }
    }

    private void UpdateTrayState()
    {
        if (model is null)
        {
            return;
        }

        var state = TrayPresentation.From(model, window?.IsVisible == true);
        if (trayIcon is not null)
        {
            trayIcon.Icon = LoadStatusIcon(state.UseActiveIcon);
            trayIcon.ToolTipText = state.ToolTipText;
        }

        if (openCloseMenuItem is not null)
        {
            openCloseMenuItem.Header = state.OpenCloseTitle;
        }

        if (authenticationMenuItem is not null)
        {
            authenticationMenuItem.Header = state.AuthenticationTitle;
            authenticationMenuItem.IsEnabled = state.AuthenticationEnabled;
        }

        if (demoModeMenuItem is not null)
        {
            demoModeMenuItem.Header = state.DemoModeTitle;
            demoModeMenuItem.IsEnabled = state.DemoModeEnabled;
        }
    }

    private static WindowIcon LoadStatusIcon(bool active)
    {
        var asset = active ? "StatusIconOn.png" : "StatusIconOff.png";
        using var iconStream = AssetLoader.Open(new Uri($"avares://TokenCoffee.App/Assets/{asset}"));
        return new WindowIcon(iconStream);
    }
}
