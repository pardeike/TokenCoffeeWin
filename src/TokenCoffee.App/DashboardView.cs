using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TokenCoffee.Core.Power;
using TokenCoffee.Core.Quota;

namespace TokenCoffee.App;

public sealed class DashboardView : Border, IDisposable
{
    private readonly AppModel model;
    private readonly PanelMenuActions menuActions;
    private readonly StackPanel content = new() { Spacing = 10 };
    private AppPalette Palette => AppTheme.For(ActualThemeVariant);

    public DashboardView(AppModel model, PanelMenuActions menuActions)
    {
        this.model = model;
        this.menuActions = menuActions;

        Width = 480;
        Height = 272;
        CornerRadius = new CornerRadius(14);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(12, 12, 12, 4);
        Child = content;

        model.PropertyChanged += OnModelChanged;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        Rebuild();
    }

    public void Dispose()
    {
        model.PropertyChanged -= OnModelChanged;
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        _ = sender;
        Dispatcher.UIThread.Post(Rebuild);
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        Rebuild();
    }

    private void Rebuild()
    {
        Background = Palette.PanelBrush;
        BorderBrush = Palette.BorderBrush;
        content.Children.Clear();
        content.Children.Add(PowerControls());
        if (!string.IsNullOrWhiteSpace(model.PowerErrorMessage))
        {
            content.Children.Add(new TextBlock
            {
                Text = model.PowerErrorMessage,
                FontSize = 11,
                Foreground = Palette.Red,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 30
            });
        }

        content.Children.Add(ShowsQuotaDashboard() ? QuotaSection() : AuthSection());
    }

    private Control PowerControls()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("340,*,28"),
            Height = 28
        };
        grid.Children.Add(SegmentedPowerPicker());

        var menuButton = new Button
        {
            Content = "...",
            FontWeight = FontWeight.Bold,
            Padding = new Thickness(0),
            Width = 24,
            Height = 24,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        var flyout = PanelMenuFlyout();
        menuButton.Flyout = flyout;
        menuButton.Click += (_, _) => flyout.ShowAt(menuButton);
        Grid.SetColumn(menuButton, 2);
        grid.Children.Add(menuButton);
        return grid;
    }

    private MenuFlyout PanelMenuFlyout()
    {
        var flyout = new MenuFlyout();
        flyout.Items.Add(MenuItem("About", menuActions.ShowAbout));
        flyout.Items.Add(new Separator());
        flyout.Items.Add(MenuItem(
            model.AuthenticationMenuTitle,
            menuActions.PerformAuthentication,
            model.CanPerformAuthenticationMenuAction));
        flyout.Items.Add(MenuItem("Close Window", menuActions.ClosePanel));
        flyout.Items.Add(MenuItem("Export Forecast Diagnostics", menuActions.ExportForecastDiagnostics));
        flyout.Items.Add(MenuItem(
            model.DemoModeMenuTitle,
            menuActions.ToggleDemoMode,
            model.CanToggleDemoMode));

        flyout.Items.Add(new Separator());
        flyout.Items.Add(MenuItem("Quit Token Coffee", menuActions.Quit));
        return flyout;
    }

    private static MenuItem MenuItem(string header, Action action, bool enabled = true)
    {
        return new MenuItem
        {
            Header = header,
            IsEnabled = enabled,
            Command = new RelayCommand(action)
        };
    }

    private Control SegmentedPowerPicker()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*"),
            Background = Palette.SegmentBackground,
            ClipToBounds = true
        };

        grid.Children.Add(PowerButton("Off", PowerSessionMode.Off, 0));
        grid.Children.Add(PowerButton("Keep PC awake", PowerSessionMode.KeepAwake, 1));
        grid.Children.Add(PowerButton("Keep screen on", PowerSessionMode.KeepAwakeDisplay, 2));
        return new Border
        {
            CornerRadius = new CornerRadius(7),
            ClipToBounds = true,
            Child = grid
        };
    }

    private Control PowerButton(string text, PowerSessionMode mode, int column)
    {
        var selected = model.PowerMode == mode;
        var container = new Border
        {
            Background = selected ? Palette.SegmentSelected : Brushes.Transparent,
            CornerRadius = new CornerRadius(7)
        };
        var button = new Button
        {
            Content = text,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.PrimaryText,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            Padding = new Thickness(4, 0),
            MinWidth = 0,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Click += (_, _) => model.SetPowerMode(mode);
        container.Child = button;
        Grid.SetColumn(container, column);
        return container;
    }

    private bool ShowsQuotaDashboard() =>
        model.SignInStatus == CodexSignInStatus.SignedIn
        || (model.SignInStatus == CodexSignInStatus.Unknown && model.QuotaSnapshot is not null);

    private Control QuotaSection()
    {
        var stack = new StackPanel
        {
            Spacing = 7
        };
        stack.Children.Add(QuotaReadout());
        stack.Children.Add(new QuotaGraphControl(
            model.GraphSamples,
            model.Projection,
            model.QuotaSnapshot,
            model.ReferenceDate)
        {
            Height = 146,
            Margin = new Thickness(0, 0, 0, 4)
        });
        stack.Children.Add(QuotaFooter());
        return stack;
    }

    private Control QuotaReadout()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"),
            Height = 42
        };
        var readoutColor = EstimateBrush(model.Projection.HighProjectedWeeklyUsedPercentAtReset
            ?? model.Projection.ProjectedWeeklyUsedPercentAtReset
            ?? model.Projection.CurrentWeeklyUsedPercent);
        grid.Children.Add(new TextBlock
        {
            Text = Percent(model.Projection.CurrentWeeklyUsedPercent),
            FontSize = 32,
            FontWeight = FontWeight.SemiBold,
            FontFamily = FontFamily.Default,
            Foreground = readoutColor,
            VerticalAlignment = VerticalAlignment.Bottom
        });

        var estimate = EstimateText();
        if (!string.IsNullOrWhiteSpace(estimate))
        {
            var estimateText = new TextBlock
            {
                Text = estimate,
                FontSize = 15,
                FontWeight = FontWeight.SemiBold,
                Foreground = readoutColor,
                Margin = new Thickness(8, 0, 0, 5),
                VerticalAlignment = VerticalAlignment.Bottom
            };
            Grid.SetColumn(estimateText, 1);
            grid.Children.Add(estimateText);
        }

        var resetText = new TextBlock
        {
            Text = ResetText(),
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.PrimaryText,
            Margin = new Thickness(0, 0, 0, 8),
            VerticalAlignment = VerticalAlignment.Bottom
        };
        Grid.SetColumn(resetText, 3);
        grid.Children.Add(resetText);
        return grid;
    }

    private Control QuotaFooter()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto")
        };
        grid.Children.Add(new TextBlock
        {
            Text = PrimaryLegendText(),
            FontSize = 12,
            Foreground = Palette.SecondaryText
        });

        var pace = new TextBlock
        {
            Text = PaceText(model.Projection.PaceState),
            FontSize = 12,
            Foreground = PaceBrush(model.Projection.PaceState),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Grid.SetColumn(pace, 2);
        grid.Children.Add(pace);
        return grid;
    }

    private Control AuthSection()
    {
        var stack = new StackPanel
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(24, 28, 24, 0)
        };

        switch (model.SignInStatus)
        {
            case CodexSignInStatus.Unknown:
                stack.Children.Add(AuthTitle("Checking Codex", "Looking for an existing ChatGPT sign-in."));
                break;
            case CodexSignInStatus.NeedsSignIn:
                stack.Children.Add(AuthTitle(
                    "Sign in to Codex",
                    model.LastQuotaErrorMessage ?? "Use your ChatGPT account to read Codex usage limits."));
                stack.Children.Add(AuthButton("Sign in", () => _ = model.BeginCodexSignInAsync()));
                break;
            case CodexSignInStatus.StartingSignIn:
                stack.Children.Add(AuthTitle("Starting Sign-In", "Contacting Codex for a device code."));
                break;
            case CodexSignInStatus.SigningIn:
                stack.Children.Add(AuthTitle("Token Coffee Device Code", "Enter this code when the browser asks for a device code."));
                stack.Children.Add(new TextBlock
                {
                    Text = model.ActiveLogin?.UserCode ?? "Waiting...",
                    FontSize = 28,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Palette.PrimaryText,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                var buttons = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                buttons.Children.Add(AuthButton("Open", OpenLoginUrl));
                buttons.Children.Add(AuthButton("Copy", CopyLoginCode));
                buttons.Children.Add(AuthButton("Cancel", model.CancelCodexSignIn));
                stack.Children.Add(buttons);
                break;
            case CodexSignInStatus.Failed:
                stack.Children.Add(AuthTitle("Sign-In Failed", model.LastQuotaErrorMessage ?? "Codex sign-in failed."));
                stack.Children.Add(AuthButton("Try again", () => _ = model.BeginCodexSignInAsync()));
                break;
            case CodexSignInStatus.SignedIn:
                break;
        }

        return new Grid
        {
            Height = 202,
            Children = { stack }
        };
    }

    private Control AuthTitle(string title, string detail)
    {
        return new StackPanel
        {
            Spacing = 7,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 18,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Palette.PrimaryText,
                    HorizontalAlignment = HorizontalAlignment.Center
                },
                new TextBlock
                {
                    Text = detail,
                    FontSize = 13,
                    Foreground = Palette.SecondaryText,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    MaxWidth = 360
                }
            }
        };
    }

    private static Button AuthButton(string text, Action action)
    {
        var button = new Button
        {
            Content = text,
            MinWidth = 82,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(12, 6)
        };
        button.Click += (_, _) => action();
        return button;
    }

    private async void OpenLoginUrl()
    {
        if (model.ActiveLogin?.VerificationUrl is null || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        await topLevel.Launcher.LaunchUriAsync(model.ActiveLogin.VerificationUrl);
    }

    private async void CopyLoginCode()
    {
        if (model.ActiveLogin?.UserCode is null || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }

        await clipboard.SetTextAsync(model.ActiveLogin.UserCode);
    }

    private string EstimateText()
    {
        var low = model.Projection.LowProjectedWeeklyUsedPercentAtReset;
        var high = model.Projection.HighProjectedWeeklyUsedPercentAtReset;
        if (low is null || high is null)
        {
            return model.Projection.ProjectedWeeklyUsedPercentAtReset is { } projected
                ? $"estimate {Percent(projected)}"
                : "";
        }

        var lowValue = (int)Math.Round(low.Value);
        var highValue = (int)Math.Round(high.Value);
        if (highValue >= 120 && lowValue == 95)
        {
            lowValue = 96;
        }

        return lowValue == highValue ? $"estimate {lowValue}%" : $"estimate {lowValue}-{highValue}%";
    }

    private string ResetText() =>
        model.Projection.WeeklyResetDate is { } resetDate
            ? resetDate.ToLocalTime().ToString("ddd HH:mm")
            : model.LastQuotaErrorDate is null ? "--:--" : "offline";

    private string PrimaryLegendText()
    {
        if (model.QuotaSnapshot?.Primary is null)
        {
            return $"5h -- • {model.QuotaSyncStatus}";
        }

        var primary = model.QuotaSnapshot.Primary;
        var reset = primary.ResetDate is null ? "" : $" -> {primary.ResetDate.Value.ToLocalTime():HH:mm}";
        var stale = model.LastQuotaErrorDate is not null && model.LastQuotaRefresh is not null
            ? $" • stale {model.LastQuotaRefresh.Value.ToLocalTime():HH:mm}"
            : "";
        return $"5h {Percent(primary.UsedPercent)}{reset} • {model.QuotaSyncStatus}{stale}";
    }

    private static string Percent(double value) => $"{(int)Math.Round(value)}%";

    private static string PaceText(QuotaPaceState pace) =>
        pace switch
        {
            QuotaPaceState.NoData => "no data",
            QuotaPaceState.Fine => "ok",
            QuotaPaceState.Watch => "careful",
            QuotaPaceState.SlowDown => "slow down",
            _ => "no data"
        };

    private IBrush PaceBrush(QuotaPaceState pace) =>
        pace switch
        {
            QuotaPaceState.Fine => Palette.Green,
            QuotaPaceState.Watch => Palette.Orange,
            QuotaPaceState.SlowDown => Palette.Red,
            _ => Palette.SecondaryText
        };

    private IBrush EstimateBrush(double value)
    {
        if (value >= 100)
        {
            return Palette.Red;
        }

        return value >= 90 ? Palette.Orange : Palette.Green;
    }
}
