using AzureOpenAIChatDemo.Models;

namespace AzureOpenAIChatDemo.Services;

/// <summary>
/// Abstraction over Azure OpenAI chat completions.
/// </summary>
public interface IOpenAIService
{
    /// <summary>
    /// Sends a chat request and returns the full assistant response.
    /// </summary>
    Task<ChatResponse> GetChatCompletionAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams chat completion tokens as they arrive from Azure OpenAI.
    /// </summary>
    IAsyncEnumerable<string> StreamChatCompletionAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default);
}
