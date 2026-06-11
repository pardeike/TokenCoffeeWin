using TokenCoffee.Core.Power;

namespace TokenCoffee.App.Power;

public interface IPowerController : IDisposable
{
    void Apply(PowerSessionMode mode);
}
