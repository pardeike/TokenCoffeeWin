using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TokenCoffee.App;

public sealed class MainWindow : Window
{
    public MainWindow(AppModel model)
    {
        Width = 480;
        Height = 272;
        MinWidth = 480;
        MinHeight = 272;
        MaxWidth = 480;
        MaxHeight = 272;
        CanResize = false;
        ShowInTaskbar = !OperatingSystem.IsWindows();
        WindowDecorations = OperatingSystem.IsWindows()
            ? Avalonia.Controls.WindowDecorations.None
            : Avalonia.Controls.WindowDecorations.Full;
        Background = AppTheme.For(ActualThemeVariant).PanelBrush;
        Title = "Token Coffee";
        Content = new DashboardView(model, () =>
        {
            Hide();
            model.SetPanelVisible(false);
        });
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActualThemeVariantProperty)
        {
            Background = AppTheme.For(ActualThemeVariant).PanelBrush;
        }
    }

    public void ShowNearTray()
    {
        var screen = Screens.Primary?.WorkingArea;
        if (screen is { } area)
        {
            Position = new PixelPoint(area.Right - 500, area.Bottom - 292);
        }

        Show();
        Activate();
    }
}
