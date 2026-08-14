using AzureOpenAIChatDemo.Models;

namespace AzureOpenAIChatDemo.Services;

/// <summary>
/// Result of compacting conversation history for a chat completion call.
/// </summary>
public sealed class CompactedConversation
{
    /// <summary>
    /// Running summary of older turns. Null when there is nothing to summarize.
    /// </summary>
    public string? Summary { get; init; }

    /// <summary>
    /// Unsummarized recent turns to send as chat messages.
    /// </summary>
    public required IReadOnlyList<ChatHistoryMessage> RecentHistory { get; init; }

    /// <summary>
    /// True when older turns were folded into <see cref="Summary"/> (or dropped
    /// after a summarization failure) and the client should trim its history.
    /// </summary>
    public bool Compacted { get; init; }

    /// <summary>
    /// Number of items in <see cref="RecentHistory"/> after compaction.
    /// </summary>
    public int RetainedHistoryCount => RecentHistory.Count;
}
