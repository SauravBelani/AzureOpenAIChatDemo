namespace AzureOpenAIChatDemo.Models;

/// <summary>
/// Streaming chat completion plus optional history-compaction metadata.
/// Summarization runs before tokens start flowing.
/// </summary>
public sealed class ChatStreamResult
{
    /// <summary>
    /// Assistant token stream.
    /// </summary>
    public required IAsyncEnumerable<string> Tokens { get; init; }

    /// <summary>
    /// Running summary of older turns when history was compacted on this request.
    /// </summary>
    public string? ConversationSummary { get; init; }

    /// <summary>
    /// Number of history turns from this request that remain unsummarized.
    /// </summary>
    public int? RetainedHistoryCount { get; init; }
}
