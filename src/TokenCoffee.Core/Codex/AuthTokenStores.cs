using System.Security.Cryptography;
using System.Text.Json;
using System.Runtime.Versioning;

namespace TokenCoffee.Core.Codex;

public interface IAuthTokenStore
{
    Task<CodexAuthTokens?> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(CodexAuthTokens tokens, CancellationToken cancellationToken = default);

    Task DeleteAsync(CancellationToken cancellationToken = default);
}

public sealed class JsonFileAuthTokenStore : IAuthTokenStore
{
    private readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);

    public JsonFileAuthTokenStore(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }

    public async Task<CodexAuthTokens?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        await using var stream = File.OpenRead(FilePath);
        return await JsonSerializer.DeserializeAsync<CodexAuthTokens>(stream, serializerOptions, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SaveAsync(CodexAuthTokens tokens, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await using var stream = File.Create(FilePath);
        await JsonSerializer.SerializeAsync(stream, tokens, serializerOptions, cancellationToken).ConfigureAwait(false);
    }

    public Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }

        return Task.CompletedTask;
    }
}

[SupportedOSPlatform("windows")]
public sealed class ProtectedFileAuthTokenStore : IAuthTokenStore
{
    private static readonly byte[] Entropy = "TokenCoffeeWin"u8.ToArray();
    private readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);

    public ProtectedFileAuthTokenStore(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }

    public async Task<CodexAuthTokens?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        var protectedData = await File.ReadAllBytesAsync(FilePath, cancellationToken).ConfigureAwait(false);
        var data = ProtectedData.Unprotect(protectedData, Entropy, DataProtectionScope.CurrentUser);
        return JsonSerializer.Deserialize<CodexAuthTokens>(data, serializerOptions);
    }

    public async Task SaveAsync(CodexAuthTokens tokens, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var data = JsonSerializer.SerializeToUtf8Bytes(tokens, serializerOptions);
        var protectedData = ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);
        await File.WriteAllBytesAsync(FilePath, protectedData, cancellationToken).ConfigureAwait(false);
    }

    public Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }

        return Task.CompletedTask;
    }
}

public static class AuthTokenStoreFactory
{
    public static IAuthTokenStore Default()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TokenCoffee");
        Directory.CreateDirectory(directory);

        return OperatingSystem.IsWindows()
            ? new ProtectedFileAuthTokenStore(Path.Combine(directory, "tokens.bin"))
            : new JsonFileAuthTokenStore(Path.Combine(directory, "tokens-dev.json"));
    }
}
