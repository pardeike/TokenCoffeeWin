using TokenCoffee.App;
using TokenCoffee.Core.Power;

namespace TokenCoffee.Tests;

public sealed class TrayPresentationTests
{
    [Fact]
    public void FromShowsBaseTooltipAndInactiveIconWhenPowerIsOff()
    {
        var state = MakeState(PowerSessionMode.Off, panelVisible: false);

        Assert.False(state.UseActiveIcon);
        Assert.Equal("Token Coffee", state.ToolTipText);
        Assert.Equal("Open", state.OpenCloseTitle);
    }

    [Fact]
    public void FromShowsKeepAwakeTooltipAndActiveIcon()
    {
        var state = MakeState(PowerSessionMode.KeepAwake, panelVisible: false);

        Assert.True(state.UseActiveIcon);
        Assert.Equal("Token Coffee - keeping PC awake", state.ToolTipText);
    }

    [Fact]
    public void FromShowsKeepScreenOnTooltipAndActiveIcon()
    {
        var state = MakeState(PowerSessionMode.KeepAwakeDisplay, panelVisible: false);

        Assert.True(state.UseActiveIcon);
        Assert.Equal("Token Coffee - keeping screen on", state.ToolTipText);
    }

    [Fact]
    public void FromShowsCloseWindowWhenPanelIsVisible()
    {
        var state = MakeState(PowerSessionMode.Off, panelVisible: true);

        Assert.Equal("Close Window", state.OpenCloseTitle);
    }

    [Fact]
    public void FromCarriesAuthenticationAndDemoMenuState()
    {
        var state = TrayPresentation.From(
            PowerSessionMode.Off,
            panelVisible: false,
            authenticationTitle: "Log out",
            authenticationEnabled: false,
            demoModeTitle: "Disable Demo Mode",
            demoModeEnabled: true);

        Assert.Equal("Log out", state.AuthenticationTitle);
        Assert.False(state.AuthenticationEnabled);
        Assert.Equal("Disable Demo Mode", state.DemoModeTitle);
        Assert.True(state.DemoModeEnabled);
    }

    private static TrayPresentation MakeState(PowerSessionMode powerMode, bool panelVisible) =>
        TrayPresentation.From(
            powerMode,
            panelVisible,
            authenticationTitle: "Log in",
            authenticationEnabled: true,
            demoModeTitle: "Enable Demo Mode",
            demoModeEnabled: true);
}
