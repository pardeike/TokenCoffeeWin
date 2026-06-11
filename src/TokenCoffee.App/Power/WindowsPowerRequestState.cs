using TokenCoffee.Core.Power;

namespace TokenCoffee.App.Power;

public readonly record struct WindowsPowerRequestState(bool SystemRequired, bool DisplayRequired)
{
    public bool RequiresHandle => SystemRequired || DisplayRequired;

    public static WindowsPowerRequestState From(PowerSessionMode mode) =>
        mode switch
        {
            PowerSessionMode.KeepAwake => new WindowsPowerRequestState(true, false),
            PowerSessionMode.KeepAwakeDisplay => new WindowsPowerRequestState(true, true),
            _ => new WindowsPowerRequestState(false, false)
        };
}
