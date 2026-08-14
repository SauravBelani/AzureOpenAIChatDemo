using System.ClientModel;
using System.Runtime.CompilerServices;
using System.Text;
using Azure.AI.OpenAI;
using AzureOpenAIChatDemo.Configuration;
using AzureOpenAIChatDemo.Models;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

namespace AzureOpenAIChatDemo.Services;

/// <summary>
/// Azure OpenAI chat completion service using the official SDK.
/// </summary>
public sealed class OpenAIService : IOpenAIService
{
    private readonly ChatClient _chatClient;
    private readonly AzureOpenAIOptions _options;
    private readonly IConversationHistoryCompactor _historyCompactor;
    private readonly ILogger<OpenAIService> _logger;

    /// <summary>
    /// Creates a new <see cref="OpenAIService"/>.
    /// </summary>
    public OpenAIService(
        AzureOpenAIClient azureOpenAIClient,
        IOptions<AzureOpenAIOptions> options,
        IConversationHistoryCompactor historyCompactor,
        ILogger<OpenAIService> logger)
    {
        ArgumentNullException.ThrowIfNull(azureOpenAIClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(historyCompactor);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options.Value;
        _historyCompactor = historyCompactor;
        _logger = logger;
        _chatClient = azureOpenAIClient.GetChatClient(_options.DeploymentName);
    }

    /// <inheritdoc />
    public async Task<ChatResponse> GetChatCompletionAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (messages, compacted) = await PrepareMessagesAsync(request, cancellationToken)
            .ConfigureAwait(false);

        _logger.LogInformation(
            "Sending chat completion request to deployment '{Deployment}' with {MessageCount} message(s).",
            _options.DeploymentName,
            messages.Count);

        try
        {
            ClientResult<ChatCompletion> result = await _chatClient
                .CompleteChatAsync(messages, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            var answer = ExtractText(result.Value);

            _logger.LogInformation(
                "Received chat completion. Finish reason: {FinishReason}. Characters: {Length}.",
                result.Value.FinishReason,
                answer.Length);

            return CreateResponse(answer, compacted);
        }
        catch (ClientResultException ex)
        {
            _logger.LogError(
                ex,
                "Azure OpenAI request failed with status {Status}.",
                ex.Status);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<ChatStreamResult> StreamChatCompletionAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (messages, compacted) = await PrepareMessagesAsync(request, cancellationToken)
            .ConfigureAwait(false);

        _logger.LogInformation(
            "Starting streaming chat completion for deployment '{Deployment}'.",
            _options.DeploymentName);

        return new ChatStreamResult
        {
            Tokens = StreamTokensAsync(messages, cancellationToken),
            ConversationSummary = compacted.Compacted ? compacted.Summary : null,
            RetainedHistoryCount = compacted.Compacted ? compacted.RetainedHistoryCount : null
        };
    }

    private async IAsyncEnumerable<string> StreamTokensAsync(
        IReadOnlyList<ChatMessage> messages,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        AsyncCollectionResult<StreamingChatCompletionUpdate> updates =
            _chatClient.CompleteChatStreamingAsync(messages, cancellationToken: cancellationToken);

        await foreach (StreamingChatCompletionUpdate update in updates.WithCancellation(cancellationToken)
            .ConfigureAwait(false))
        {
            foreach (ChatMessageContentPart part in update.ContentUpdate)
            {
                if (!string.IsNullOrEmpty(part.Text))
                {
                    yield return part.Text;
                }
            }
        }

        _logger.LogInformation("Streaming chat completion finished.");
    }

    private async Task<(List<ChatMessage> Messages, CompactedConversation Compacted)> PrepareMessagesAsync(
        ChatRequest request,
        CancellationToken cancellationToken)
    {
        CompactedConversation compacted = await _historyCompactor
            .CompactAsync(request.History, request.ConversationSummary, cancellationToken)
            .ConfigureAwait(false);

        return (BuildMessages(request.Message, _options.SystemPrompt, compacted), compacted);
    }

    private static ChatResponse CreateResponse(string answer, CompactedConversation compacted)
    {
        return new ChatResponse
        {
            Answer = answer,
            ConversationSummary = compacted.Compacted ? compacted.Summary : null,
            RetainedHistoryCount = compacted.Compacted ? compacted.RetainedHistoryCount : null
        };
    }

    private static List<ChatMessage> BuildMessages(
        string userMessage,
        string systemPrompt,
        CompactedConversation compacted)
    {
        var systemContent = string.IsNullOrWhiteSpace(compacted.Summary)
            ? systemPrompt
            : $"{systemPrompt}{Environment.NewLine}{Environment.NewLine}Conversation summary so far:{Environment.NewLine}{compacted.Summary}";

        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(systemContent)
        };

        foreach (var turn in compacted.RecentHistory)
        {
            messages.Add(turn.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase)
                ? new AssistantChatMessage(turn.Content)
                : new UserChatMessage(turn.Content));
        }

        messages.Add(new UserChatMessage(userMessage));
        return messages;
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
