using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TokenCoffee.App;

public sealed class AboutWindow : Window
{
    public AboutWindow()
    {
        Width = 340;
        Height = 170;
        CanResize = false;
        Title = "About Token Coffee";
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = AppTheme.For(ActualThemeVariant).PanelBrush;
        Content = ContentView();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActualThemeVariantProperty)
        {
            Background = AppTheme.For(ActualThemeVariant).PanelBrush;
            Content = ContentView();
        }
    }

    private Control ContentView()
    {
        var palette = AppTheme.For(ActualThemeVariant);
        var closeButton = new Button
        {
            Content = "Close",
            MinWidth = 78,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(14, 6)
        };
        closeButton.Click += (_, _) => Close();

        return new Border
        {
            Padding = new Thickness(20, 18),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Token Coffee",
                        FontSize = 22,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = palette.PrimaryText,
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    },
                    new TextBlock
                    {
                        Text = "Windows port",
                        FontSize = 13,
                        Foreground = palette.SecondaryText,
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    },
                    new TextBlock
                    {
                        Text = ".NET 10 + Avalonia",
                        FontSize = 12,
                        Foreground = palette.SecondaryText,
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    },
                    closeButton
                }
            }
        };
    }
}
