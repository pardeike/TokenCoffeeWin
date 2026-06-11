namespace TokenCoffee.App.Power;

public static class PowerControllerFactory
{
    public static IPowerController Create() =>
        OperatingSystem.IsWindows() ? new WindowsPowerController() : new NoopPowerController();
}
