using TokenCoffee.Core.Power;

namespace TokenCoffee.App.Power;

public sealed class NoopPowerController : IPowerController
{
    public void Apply(PowerSessionMode mode)
    {
        _ = mode;
    }

    public void Dispose()
    {
    }
}
