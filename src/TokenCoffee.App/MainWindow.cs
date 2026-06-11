using Avalonia;
using Avalonia.Controls;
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

    public void ShowNearTray()
    {
        var screen = Screens.Primary?.WorkingArea;
        if (screen is { } area)
        {
            Position = PanelPlacement.NearBottomRight(area, new PixelSize(PanelWidth, PanelHeight));
        }

        Show();
        Activate();
    }
}
