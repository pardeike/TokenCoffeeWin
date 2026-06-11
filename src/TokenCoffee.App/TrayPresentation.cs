using TokenCoffee.Core.Power;

namespace TokenCoffee.App;

public sealed record TrayPresentation(
    bool UseActiveIcon,
    string ToolTipText,
    string OpenCloseTitle,
    string AuthenticationTitle,
    bool AuthenticationEnabled,
    string DemoModeTitle,
    bool DemoModeEnabled)
{
    public static TrayPresentation From(AppModel model, bool panelVisible) =>
        From(
            model.PowerMode,
            panelVisible,
            model.AuthenticationMenuTitle,
            model.CanPerformAuthenticationMenuAction,
            model.DemoModeMenuTitle,
            model.CanToggleDemoMode);

    public static TrayPresentation From(
        PowerSessionMode powerMode,
        bool panelVisible,
        string authenticationTitle,
        bool authenticationEnabled,
        string demoModeTitle,
        bool demoModeEnabled) =>
        new(
            powerMode != PowerSessionMode.Off,
            powerMode switch
            {
                PowerSessionMode.KeepAwake => "Token Coffee - keeping PC awake",
                PowerSessionMode.KeepAwakeDisplay => "Token Coffee - keeping screen on",
                _ => "Token Coffee"
            },
            panelVisible ? "Close Window" : "Open",
            authenticationTitle,
            authenticationEnabled,
            demoModeTitle,
            demoModeEnabled);
}
