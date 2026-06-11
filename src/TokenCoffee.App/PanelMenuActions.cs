namespace TokenCoffee.App;

public sealed record PanelMenuActions(
    Action ShowAbout,
    Action ClosePanel,
    Action PerformAuthentication,
    Action ExportForecastDiagnostics,
    Action Quit)
{
    public static PanelMenuActions CloseOnly(Action closePanel) =>
        new(() => { }, closePanel, () => { }, () => { }, () => { });
}
