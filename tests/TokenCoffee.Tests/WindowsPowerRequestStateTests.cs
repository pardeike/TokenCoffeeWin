using TokenCoffee.App.Power;
using TokenCoffee.Core.Power;

namespace TokenCoffee.Tests;

public sealed class WindowsPowerRequestStateTests
{
    [Fact]
    public void FromOffDisablesSystemAndDisplayRequests()
    {
        var state = WindowsPowerRequestState.From(PowerSessionMode.Off);

        Assert.False(state.SystemRequired);
        Assert.False(state.DisplayRequired);
        Assert.False(state.RequiresHandle);
    }

    [Fact]
    public void FromKeepAwakeEnablesOnlySystemRequest()
    {
        var state = WindowsPowerRequestState.From(PowerSessionMode.KeepAwake);

        Assert.True(state.SystemRequired);
        Assert.False(state.DisplayRequired);
        Assert.True(state.RequiresHandle);
    }

    [Fact]
    public void FromKeepAwakeDisplayEnablesSystemAndDisplayRequests()
    {
        var state = WindowsPowerRequestState.From(PowerSessionMode.KeepAwakeDisplay);

        Assert.True(state.SystemRequired);
        Assert.True(state.DisplayRequired);
        Assert.True(state.RequiresHandle);
    }
}
