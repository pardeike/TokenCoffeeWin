using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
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
            model = new AppModel(
                new CodexNativeClient(),
                QuotaSampleStore.Default(),
                PowerControllerFactory.Create(),
                AppSettingsStore.Default(),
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
            desktop.Exit += (_, _) => model.Dispose();
            model.PropertyChanged += (_, _) => UpdateTrayState();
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
                    window.ShowNearTray();
                    model.SetPanelVisible(true);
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
            window.ShowNearTray();
            model?.SetPanelVisible(true);
            UpdateTrayState();
        }
    }

    private void ClosePanel()
    {
        if (window is null)
        {
            return;
        }

        window.Hide();
        model?.SetPanelVisible(false);
        UpdateTrayState();
    }

    private void UpdateTrayState()
    {
        if (model is null)
        {
            return;
        }

        if (trayIcon is not null)
        {
            trayIcon.Icon = LoadStatusIcon(model.PowerMode != TokenCoffee.Core.Power.PowerSessionMode.Off);
            trayIcon.ToolTipText = model.PowerMode switch
            {
                TokenCoffee.Core.Power.PowerSessionMode.KeepAwake => "Token Coffee - keeping PC awake",
                TokenCoffee.Core.Power.PowerSessionMode.KeepAwakeDisplay => "Token Coffee - keeping screen on",
                _ => "Token Coffee"
            };
        }

        if (openCloseMenuItem is not null)
        {
            openCloseMenuItem.Header = window?.IsVisible == true ? "Close Window" : "Open";
        }

        if (authenticationMenuItem is not null)
        {
            authenticationMenuItem.Header = model.AuthenticationMenuTitle;
            authenticationMenuItem.IsEnabled = model.CanPerformAuthenticationMenuAction;
        }

        if (demoModeMenuItem is not null)
        {
            demoModeMenuItem.Header = model.DemoModeMenuTitle;
            demoModeMenuItem.IsEnabled = model.CanToggleDemoMode;
        }
    }

    private static WindowIcon LoadStatusIcon(bool active)
    {
        var asset = active ? "StatusIconOn.png" : "StatusIconOff.png";
        using var iconStream = AssetLoader.Open(new Uri($"avares://TokenCoffee.App/Assets/{asset}"));
        return new WindowIcon(iconStream);
    }
}
