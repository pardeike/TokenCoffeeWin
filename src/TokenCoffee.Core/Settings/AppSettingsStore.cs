using System.Text.Json;
using System.Text.Json.Serialization;
using TokenCoffee.Core.Power;

namespace TokenCoffee.Core.Settings;

public sealed record AppWindowPosition(int X, int Y);

public sealed record AppSettings(
    PowerSessionMode PreferredPowerMode,
    AppWindowPosition? PanelPosition = null)
{
    public static AppSettings Default { get; } = new(PowerSessionMode.Off);
}

public sealed class AppSettingsStore
{
    private readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public AppSettingsStore(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }

    public static AppSettingsStore Default()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TokenCoffee");
        Directory.CreateDirectory(directory);
        return new AppSettingsStore(Path.Combine(directory, "settings.json"));
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath))
        {
            return AppSettings.Default;
        }

        try
        {
            await using var stream = File.OpenRead(FilePath);
            return await JsonSerializer.DeserializeAsync<AppSettings>(stream, serializerOptions, cancellationToken)
                .ConfigureAwait(false)
                ?? AppSettings.Default;
        }
        catch (JsonException)
        {
            return AppSettings.Default;
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await using var stream = File.Create(FilePath);
        await JsonSerializer.SerializeAsync(stream, settings, serializerOptions, cancellationToken).ConfigureAwait(false);
    }
}
