using Avalonia;
using TokenCoffee.App;

namespace TokenCoffee.Tests;

public sealed class PanelPlacementTests
{
    [Fact]
    public void NearBottomRightKeepsDefaultMarginInsideWorkingArea()
    {
        var position = PanelPlacement.NearBottomRight(
            new PixelRect(0, 0, 1920, 1040),
            new PixelSize(MainWindow.PanelWidth, MainWindow.PanelHeight));

        Assert.Equal(new PixelPoint(1420, 748), position);
    }

    [Fact]
    public void NearBottomRightClampsToLeftEdgeWhenWorkingAreaIsNarrow()
    {
        var position = PanelPlacement.NearBottomRight(
            new PixelRect(0, 0, 420, 1040),
            new PixelSize(MainWindow.PanelWidth, MainWindow.PanelHeight));

        Assert.Equal(new PixelPoint(0, 748), position);
    }

    [Fact]
    public void NearBottomRightClampsToTopEdgeWhenWorkingAreaIsShort()
    {
        var position = PanelPlacement.NearBottomRight(
            new PixelRect(0, 0, 1920, 240),
            new PixelSize(MainWindow.PanelWidth, MainWindow.PanelHeight));

        Assert.Equal(new PixelPoint(1420, 0), position);
    }

    [Fact]
    public void NearBottomRightPreservesNegativeMonitorCoordinates()
    {
        var position = PanelPlacement.NearBottomRight(
            new PixelRect(-1440, 120, 1440, 900),
            new PixelSize(MainWindow.PanelWidth, MainWindow.PanelHeight));

        Assert.Equal(new PixelPoint(-500, 728), position);
    }

    [Fact]
    public void RestoreWithinWorkingAreaPreservesVisibleSavedPosition()
    {
        var position = PanelPlacement.RestoreWithinWorkingArea(
            new PixelPoint(300, 420),
            new PixelRect(0, 0, 1920, 1040),
            new PixelSize(MainWindow.PanelWidth, MainWindow.PanelHeight));

        Assert.Equal(new PixelPoint(300, 420), position);
    }

    [Fact]
    public void RestoreWithinWorkingAreaClampsStaleSavedPosition()
    {
        var position = PanelPlacement.RestoreWithinWorkingArea(
            new PixelPoint(3000, -200),
            new PixelRect(0, 0, 1920, 1040),
            new PixelSize(MainWindow.PanelWidth, MainWindow.PanelHeight));

        Assert.Equal(new PixelPoint(1440, 0), position);
    }
}
