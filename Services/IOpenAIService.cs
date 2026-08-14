using AzureOpenAIChatDemo.Models;

namespace AzureOpenAIChatDemo.Services;

/// <summary>
/// Abstraction over Azure OpenAI chat completions.
/// </summary>
public interface IOpenAIService
{
    /// <summary>
    /// Sends a chat request and returns the full assistant response.
    /// Older history may be summarized before the completion call.
    /// </summary>
    Task<ChatResponse> GetChatCompletionAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams chat completion tokens as they arrive from Azure OpenAI.
    /// Older history may be summarized before tokens start flowing.
    /// </summary>
    Task<ChatStreamResult> StreamChatCompletionAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default);
}
