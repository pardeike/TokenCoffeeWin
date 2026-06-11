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
    private TrayIcon? trayIcon;
    private AppModel? model;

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

            window = new MainWindow(model);
            desktop.MainWindow = window;
            desktop.Exit += (_, _) => model.Dispose();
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
        using var iconStream = AssetLoader.Open(new Uri("avares://TokenCoffee.App/Assets/StatusIconOff.png"));
        var menu = new NativeMenu();
        menu.Items.Add(new NativeMenuItem("Open") { Command = new RelayCommand(TogglePanel) });
        menu.Items.Add(new NativeMenuItem("Log in") { Command = new RelayCommand(() => _ = model.BeginCodexSignInAsync()) });
        menu.Items.Add(new NativeMenuItem("Log out") { Command = new RelayCommand(() => _ = model.LogoutCodexAsync()) });
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(new NativeMenuItem("Quit Token Coffee") { Command = new RelayCommand(() => desktop.Shutdown()) });

        trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(iconStream),
            ToolTipText = "Token Coffee",
            Command = new RelayCommand(TogglePanel),
            Menu = menu,
            IsVisible = true
        };
        TrayIcon.SetIcons(this, new TrayIcons { trayIcon });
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

    private void TogglePanel()
    {
        if (window is null)
        {
            return;
        }

        if (window.IsVisible)
        {
            window.Hide();
            model?.SetPanelVisible(false);
        }
        else
        {
            window.ShowNearTray();
            model?.SetPanelVisible(true);
        }
    }
}
