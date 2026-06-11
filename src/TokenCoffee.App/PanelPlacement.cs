using Avalonia;

namespace TokenCoffee.App;

public static class PanelPlacement
{
    public const int DefaultMargin = 20;

    public static PixelPoint NearBottomRight(
        PixelRect workingArea,
        PixelSize panelSize,
        int margin = DefaultMargin)
    {
        var desiredX = workingArea.Right - panelSize.Width - margin;
        var desiredY = workingArea.Bottom - panelSize.Height - margin;
        return new PixelPoint(
            ClampToVisibleOrigin(desiredX, workingArea.X, workingArea.Right - panelSize.Width),
            ClampToVisibleOrigin(desiredY, workingArea.Y, workingArea.Bottom - panelSize.Height));
    }

    public static PixelPoint RestoreWithinWorkingArea(
        PixelPoint savedPosition,
        PixelRect workingArea,
        PixelSize panelSize) =>
        new(
            ClampToVisibleOrigin(savedPosition.X, workingArea.X, workingArea.Right - panelSize.Width),
            ClampToVisibleOrigin(savedPosition.Y, workingArea.Y, workingArea.Bottom - panelSize.Height));

    private static int ClampToVisibleOrigin(int desired, int minimum, int maximum) =>
        maximum < minimum ? minimum : Math.Clamp(desired, minimum, maximum);
}
