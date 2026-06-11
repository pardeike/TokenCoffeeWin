#if DEBUG
using TokenCoffee.Core.Codex;

namespace TokenCoffee.App;

internal sealed class MockCodexClient : ICodexClient
{
    public Task<CodexRateLimitFetchResult> FetchAsync(CancellationToken cancellationToken = default) =>
        throw new CodexClientException("Codex needs ChatGPT sign-in.", needsSignIn: true);

    public Task<CodexDeviceCodeLogin> BeginDeviceCodeLoginAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new CodexDeviceCodeLogin(
            "local-smoke-login",
            new Uri("https://auth.example.test/device"),
            "LOCAL-1234"));

    public async Task<CodexAuthTokens> CompleteDeviceCodeLoginAsync(
        string deviceAuthId,
        string userCode,
        CancellationToken cancellationToken = default)
    {
        _ = deviceAuthId;
        _ = userCode;
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        return new CodexAuthTokens("id-token", "access-token", "refresh-token", DateTimeOffset.Now);
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
#endif
