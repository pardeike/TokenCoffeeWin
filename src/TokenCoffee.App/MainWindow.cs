using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace TokenCoffee.App;

public sealed class MainWindow : Window
{
    public const int PanelWidth = 480;
    public const int PanelHeight = 272;

    public MainWindow(AppModel model, PanelMenuActions? menuActions = null)
    {
        Width = PanelWidth;
        Height = PanelHeight;
        MinWidth = PanelWidth;
        MinHeight = PanelHeight;
        MaxWidth = PanelWidth;
        MaxHeight = PanelHeight;
        CanResize = false;
        ShowInTaskbar = !OperatingSystem.IsWindows();
        WindowDecorations = OperatingSystem.IsWindows()
            ? Avalonia.Controls.WindowDecorations.None
            : Avalonia.Controls.WindowDecorations.Full;
        Background = AppTheme.For(ActualThemeVariant).PanelBrush;
        Title = "Token Coffee";
        var actions = menuActions ?? PanelMenuActions.CloseOnly(() =>
        {
            Hide();
            model.SetPanelVisible(false);
        });
        Content = new DashboardView(model, actions);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActualThemeVariantProperty)
        {
            Background = AppTheme.For(ActualThemeVariant).PanelBrush;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (OperatingSystem.IsWindows()
            && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            && !IsInteractiveSource(e.Source))
        {
            BeginMoveDrag(e);
        }
    }

    public void ShowNearTray(PixelPoint? savedPosition = null)
    {
        var screen = savedPosition is { } requestedPosition
            ? Screens.ScreenFromPoint(requestedPosition)?.WorkingArea ?? Screens.Primary?.WorkingArea
            : Screens.Primary?.WorkingArea;
        if (screen is { } area)
        {
            var panelSize = new PixelSize(PanelWidth, PanelHeight);
            Position = savedPosition is { } position
                ? PanelPlacement.RestoreWithinWorkingArea(position, area, panelSize)
                : PanelPlacement.NearBottomRight(area, panelSize);
        }

        Show();
        Activate();
    }

    private static bool IsInteractiveSource(object? source)
    {
        for (var current = source as Control; current is not null; current = current.Parent as Control)
        {
            if (current is Button or MenuItem)
            {
                return true;
            }
        }

        return false;
    }
}
