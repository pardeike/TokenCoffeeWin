using TokenCoffee.Core.Power;
using TokenCoffee.Core.Settings;

namespace TokenCoffee.Tests;

public sealed class AppSettingsStoreTests
{
    [Fact]
    public async Task LoadDefaultsToOffWhenFileIsMissing()
    {
        var store = new AppSettingsStore(TemporaryFilePath());

        var settings = await store.LoadAsync();

        Assert.Equal(PowerSessionMode.Off, settings.PreferredPowerMode);
    }

    [Fact]
    public async Task StoreRoundTripsPreferredPowerMode()
    {
        var filePath = TemporaryFilePath();
        var store = new AppSettingsStore(filePath);

        await store.SaveAsync(new AppSettings(PowerSessionMode.KeepAwakeDisplay));
        var settings = await store.LoadAsync();

        Assert.Equal(PowerSessionMode.KeepAwakeDisplay, settings.PreferredPowerMode);
    }

    [Fact]
    public async Task StoreRoundTripsPanelPosition()
    {
        var filePath = TemporaryFilePath();
        var store = new AppSettingsStore(filePath);

        await store.SaveAsync(new AppSettings(PowerSessionMode.KeepAwake, new AppWindowPosition(120, 240)));
        var settings = await store.LoadAsync();

        Assert.Equal(PowerSessionMode.KeepAwake, settings.PreferredPowerMode);
        Assert.Equal(new AppWindowPosition(120, 240), settings.PanelPosition);
    }

    [Fact]
    public async Task LoadDefaultsToOffWhenFileIsInvalid()
    {
        var filePath = TemporaryFilePath();
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        await File.WriteAllTextAsync(filePath, "{\"preferredPowerMode\":\"not-a-mode\"}");
        var store = new AppSettingsStore(filePath);

        var settings = await store.LoadAsync();

        Assert.Equal(PowerSessionMode.Off, settings.PreferredPowerMode);
    }

    private static string TemporaryFilePath() =>
        Path.Combine(Path.GetTempPath(), "TokenCoffeeWinTests", Guid.NewGuid().ToString("N"), "settings.json");
}
