using System.Text.Json.Serialization;

namespace AzureOpenAIChatDemo.Models;

/// <summary>
/// Chat completion response returned by the API.
/// </summary>
public sealed class ChatResponse
{
    /// <summary>
    /// The assistant's reply text.
    /// </summary>
    /// <example>Dependency Injection (DI) is a design pattern...</example>
    public required string Answer { get; init; }

    /// <summary>
    /// Running summary of older conversation turns. When set, send it back
    /// on the next request as <c>conversationSummary</c> and keep only the
    /// last <see cref="RetainedHistoryCount"/> items from the history that
    /// was sent (plus the current turn).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConversationSummary { get; init; }

    /// <summary>
    /// Number of history turns from this request that remain unsummarized.
    /// Present only when history was compacted on this turn.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RetainedHistoryCount { get; init; }
}
