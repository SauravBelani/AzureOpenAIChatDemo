using System.ComponentModel.DataAnnotations;

namespace AzureOpenAIChatDemo.Models;

/// <summary>
/// Incoming chat completion request.
/// </summary>
public sealed class ChatRequest
{
    /// <summary>
    /// The user message to send to Azure OpenAI.
    /// </summary>
    /// <example>Explain Dependency Injection in .NET</example>
    [Required(ErrorMessage = "Message is required.")]
    [MinLength(1, ErrorMessage = "Message cannot be empty.")]
    [MaxLength(8000, ErrorMessage = "Message cannot exceed 8000 characters.")]
    public required string Message { get; init; }

    /// <summary>
    /// Optional prior conversation turns for multi-turn chat.
    /// Send only turns that have not already been folded into
    /// <see cref="ConversationSummary"/>.
    /// </summary>
    public IReadOnlyList<ChatHistoryMessage>? History { get; init; }

    /// <summary>
    /// Optional running summary of older turns already compacted
    /// on a previous request. Send this back unchanged until the
    /// API returns a newer summary.
    /// </summary>
    [MaxLength(8000, ErrorMessage = "Conversation summary cannot exceed 8000 characters.")]
    public string? ConversationSummary { get; init; }
}

/// <summary>
/// A single turn in a conversation history.
/// </summary>
public sealed class ChatHistoryMessage
{
    /// <summary>
    /// Role of the speaker: <c>user</c> or <c>assistant</c>.
    /// </summary>
    /// <example>user</example>
    [Required]
    [RegularExpression("^(user|assistant)$", ErrorMessage = "Role must be 'user' or 'assistant'.")]
    public required string Role { get; init; }

    /// <summary>
    /// Content of the message.
    /// </summary>
    [Required]
    [MinLength(1)]
    public required string Content { get; init; }
}
