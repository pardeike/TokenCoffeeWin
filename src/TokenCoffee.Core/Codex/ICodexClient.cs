namespace TokenCoffee.Core.Codex;

public interface ICodexClient
{
    Task<CodexRateLimitFetchResult> FetchAsync(CancellationToken cancellationToken = default);

    Task<CodexDeviceCodeLogin> BeginDeviceCodeLoginAsync(CancellationToken cancellationToken = default);

    Task<CodexAuthTokens> CompleteDeviceCodeLoginAsync(
        string deviceAuthId,
        string userCode,
        CancellationToken cancellationToken = default);

    Task LogoutAsync(CancellationToken cancellationToken = default);
}
