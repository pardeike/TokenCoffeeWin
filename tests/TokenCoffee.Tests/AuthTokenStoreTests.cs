using TokenCoffee.Core.Codex;

namespace TokenCoffee.Tests;

public sealed class AuthTokenStoreTests
{
    [Fact]
    public async Task JsonFileAuthTokenStoreRoundTripsTokensAcrossInstances()
    {
        var filePath = TemporaryTokenPath();
        var saved = Tokens("id-token", "access-token", "refresh-token");

        await new JsonFileAuthTokenStore(filePath).SaveAsync(saved);
        var loaded = await new JsonFileAuthTokenStore(filePath).LoadAsync();

        Assert.Equal(saved, loaded);
    }

    [Fact]
    public async Task JsonFileAuthTokenStoreDeleteRemovesStoredTokens()
    {
        var filePath = TemporaryTokenPath();
        var store = new JsonFileAuthTokenStore(filePath);

        await store.SaveAsync(Tokens("id-token", "access-token", "refresh-token"));
        await store.DeleteAsync();
        var loaded = await new JsonFileAuthTokenStore(filePath).LoadAsync();

        Assert.Null(loaded);
        Assert.False(File.Exists(filePath));
    }

    [Fact]
    public async Task CodexNativeClientLogoutDeletesStoredTokens()
    {
        var filePath = TemporaryTokenPath();
        var store = new JsonFileAuthTokenStore(filePath);
        await store.SaveAsync(Tokens("id-token", "access-token", "refresh-token"));
        var client = new CodexNativeClient(tokenStore: store);

        await client.LogoutAsync();

        Assert.Null(await new JsonFileAuthTokenStore(filePath).LoadAsync());
        Assert.False(File.Exists(filePath));
    }

    private static string TemporaryTokenPath() =>
        Path.Combine(Path.GetTempPath(), "TokenCoffeeWinTests", Guid.NewGuid().ToString("N"), "tokens-dev.json");

    private static CodexAuthTokens Tokens(string idToken, string accessToken, string refreshToken) =>
        new(idToken, accessToken, refreshToken, new DateTimeOffset(2026, 6, 11, 12, 0, 0, TimeSpan.Zero));
}
