using Avalonia;

namespace TokenCoffee.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppRuntimeOptions.Current = AppRuntimeOptions.Parse(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
