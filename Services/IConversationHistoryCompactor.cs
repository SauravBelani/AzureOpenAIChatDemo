using AzureOpenAIChatDemo.Models;

namespace AzureOpenAIChatDemo.Services;

/// <summary>
/// Compacts growing conversation history by summarizing older turns.
/// </summary>
public interface IConversationHistoryCompactor
{
    /// <summary>
    /// Returns recent turns plus an optional running summary when history
    /// exceeds the configured size limits.
    /// </summary>
    Task<CompactedConversation> CompactAsync(
        IReadOnlyList<ChatHistoryMessage>? history,
        string? existingSummary,
        CancellationToken cancellationToken = default);
}
