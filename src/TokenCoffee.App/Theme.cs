using Avalonia.Media;
using Avalonia.Styling;

namespace TokenCoffee.App;

internal sealed record AppPalette(
    IBrush PanelBrush,
    IBrush BorderBrush,
    IBrush PrimaryText,
    IBrush SecondaryText,
    IBrush GraphGrid,
    IBrush Blue,
    IBrush Green,
    IBrush Orange,
    IBrush Red,
    IBrush DayBand,
    IBrush OverLimitBand,
    IBrush ForecastCorridor,
    IBrush SegmentSelected,
    IBrush SegmentBackground);

internal static class AppTheme
{
    private static readonly AppPalette Light = new(
        new SolidColorBrush(Color.FromArgb(246, 246, 246, 246)),
        new SolidColorBrush(Color.FromArgb(72, 0, 0, 0)),
        new SolidColorBrush(Color.FromRgb(26, 26, 26)),
        new SolidColorBrush(Color.FromRgb(104, 104, 104)),
        new SolidColorBrush(Color.FromArgb(70, 125, 125, 125)),
        new SolidColorBrush(Color.FromRgb(0, 122, 255)),
        new SolidColorBrush(Color.FromRgb(36, 145, 65)),
        new SolidColorBrush(Color.FromRgb(217, 126, 0)),
        new SolidColorBrush(Color.FromRgb(215, 57, 57)),
        new SolidColorBrush(Color.FromArgb(10, 0, 0, 0)),
        new SolidColorBrush(Color.FromArgb(12, 215, 57, 57)),
        new SolidColorBrush(Color.FromArgb(22, 215, 57, 57)),
        new SolidColorBrush(Color.FromRgb(255, 255, 255)),
        new SolidColorBrush(Color.FromRgb(228, 228, 228)));

    private static readonly AppPalette Dark = new(
        new SolidColorBrush(Color.FromArgb(248, 31, 32, 36)),
        new SolidColorBrush(Color.FromArgb(96, 255, 255, 255)),
        new SolidColorBrush(Color.FromRgb(242, 242, 242)),
        new SolidColorBrush(Color.FromRgb(170, 170, 170)),
        new SolidColorBrush(Color.FromArgb(76, 170, 170, 170)),
        new SolidColorBrush(Color.FromRgb(83, 162, 255)),
        new SolidColorBrush(Color.FromRgb(88, 196, 113)),
        new SolidColorBrush(Color.FromRgb(255, 179, 64)),
        new SolidColorBrush(Color.FromRgb(255, 78, 98)),
        new SolidColorBrush(Color.FromArgb(12, 255, 255, 255)),
        new SolidColorBrush(Color.FromArgb(14, 255, 78, 98)),
        new SolidColorBrush(Color.FromArgb(26, 255, 78, 98)),
        new SolidColorBrush(Color.FromRgb(86, 88, 94)),
        new SolidColorBrush(Color.FromRgb(50, 52, 58)));

    public static AppPalette For(ThemeVariant? themeVariant) =>
        themeVariant == ThemeVariant.Dark ? Dark : Light;
}
