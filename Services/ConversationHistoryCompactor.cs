using System.ClientModel;
using System.Text;
using Azure.AI.OpenAI;
using AzureOpenAIChatDemo.Configuration;
using AzureOpenAIChatDemo.Models;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

namespace AzureOpenAIChatDemo.Services;

/// <summary>
/// Summarizes older conversation turns with Azure OpenAI when history
/// exceeds configured message-count or character-length limits.
/// </summary>
public sealed class ConversationHistoryCompactor : IConversationHistoryCompactor
{
    private readonly ChatClient _chatClient;
    private readonly HistorySummarizationOptions _options;
    private readonly ILogger<ConversationHistoryCompactor> _logger;

    /// <summary>
    /// Creates a new <see cref="ConversationHistoryCompactor"/>.
    /// </summary>
    public ConversationHistoryCompactor(
        AzureOpenAIClient azureOpenAIClient,
        IOptions<AzureOpenAIOptions> options,
        ILogger<ConversationHistoryCompactor> logger)
    {
        ArgumentNullException.ThrowIfNull(azureOpenAIClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options.Value.HistorySummarization ?? new HistorySummarizationOptions();
        _logger = logger;
        _chatClient = azureOpenAIClient.GetChatClient(options.Value.DeploymentName);
    }

    /// <inheritdoc />
    public async Task<CompactedConversation> CompactAsync(
        IReadOnlyList<ChatHistoryMessage>? history,
        string? existingSummary,
        CancellationToken cancellationToken = default)
    {
        var turns = history ?? Array.Empty<ChatHistoryMessage>();
        var summary = string.IsNullOrWhiteSpace(existingSummary) ? null : existingSummary.Trim();

        if (!_options.Enabled || turns.Count == 0)
        {
            return PassThrough(turns, summary);
        }

        var keepRecent = Math.Clamp(_options.KeepRecentMessages, 2, 100);
        var maxMessages = Math.Max(keepRecent + 2, _options.MaxHistoryMessages);

        if (!ShouldCompact(turns, summary, keepRecent, maxMessages))
        {
            return PassThrough(turns, summary);
        }

        keepRecent = AlignToTurnBoundary(turns, keepRecent);
        var older = turns.Take(turns.Count - keepRecent).ToArray();
        var recent = turns.Skip(turns.Count - keepRecent).ToArray();

        if (older.Length == 0)
        {
            return PassThrough(turns, summary);
        }

        _logger.LogInformation(
            "Compacting conversation history: summarizing {OlderCount} turn(s), keeping {RecentCount} recent turn(s).",
            older.Length,
            recent.Length);

        try
        {
            var compactedSummary = await SummarizeAsync(summary, older, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogInformation(
                "History summarization succeeded. Summary length: {Length} character(s).",
                compactedSummary.Length);

            return new CompactedConversation
            {
                Summary = compactedSummary,
                RecentHistory = recent,
                Compacted = true
            };
        }
        catch (Exception ex) when (ex is ClientResultException
            or HttpRequestException
            or TimeoutException
            or InvalidOperationException)
        {
            _logger.LogWarning(
                ex,
                "History summarization failed; retaining the existing summary and truncating to {RecentCount} recent turn(s).",
                recent.Length);

            return new CompactedConversation
            {
                Summary = summary,
                RecentHistory = recent,
                Compacted = true
            };
        }
    }

    private bool ShouldCompact(
        IReadOnlyList<ChatHistoryMessage> turns,
        string? existingSummary,
        int keepRecent,
        int maxMessages)
    {
        if (turns.Count <= keepRecent)
        {
            return false;
        }

        if (turns.Count >= maxMessages)
        {
            return true;
        }

        var characterCount = existingSummary?.Length ?? 0;
        foreach (var turn in turns)
        {
            characterCount += turn.Content.Length;
        }

        return characterCount > _options.MaxHistoryCharacters;
    }

    private async Task<string> SummarizeAsync(
        string? existingSummary,
        IReadOnlyList<ChatHistoryMessage> olderTurns,
        CancellationToken cancellationToken)
    {
        var prompt = string.IsNullOrWhiteSpace(_options.Prompt)
            ? new HistorySummarizationOptions().Prompt
            : _options.Prompt;

        var body = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(existingSummary))
        {
            body.AppendLine("Existing summary:");
            body.AppendLine(existingSummary);
            body.AppendLine();
        }

        body.AppendLine("Conversation turns to fold into the summary:");
        foreach (var turn in olderTurns)
        {
            body.Append(turn.Role);
            body.Append(": ");
            body.AppendLine(turn.Content);
        }

        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(prompt),
            new UserChatMessage(body.ToString())
        };

        ClientResult<ChatCompletion> result = await _chatClient
            .CompleteChatAsync(messages, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var text = ExtractText(result.Value);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Summarization returned an empty completion.");
        }

        return text.Trim();
    }

    /// <summary>
    /// Prefer keeping a user turn at the start of the retained window so a
    /// user/assistant pair is not split across the summary and recent history.
    /// </summary>
    private static int AlignToTurnBoundary(IReadOnlyList<ChatHistoryMessage> turns, int keepRecent)
    {
        keepRecent = Math.Min(keepRecent, turns.Count);
        if (keepRecent == turns.Count)
        {
            return keepRecent;
        }

        var firstRetained = turns[turns.Count - keepRecent];
        if (firstRetained.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase))
        {
            keepRecent = Math.Min(keepRecent + 1, turns.Count);
        }

        return keepRecent;
    }

    private static CompactedConversation PassThrough(
        IReadOnlyList<ChatHistoryMessage> turns,
        string? summary)
    {
        return new CompactedConversation
        {
            Summary = summary,
            RecentHistory = turns,
            Compacted = false
        };
    }

    private static string ExtractText(ChatCompletion completion)
    {
        if (completion.Content is null || completion.Content.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (ChatMessageContentPart part in completion.Content)
        {
            if (!string.IsNullOrEmpty(part.Text))
            {
                builder.Append(part.Text);
            }
        }

        return builder.ToString();
    }
}
