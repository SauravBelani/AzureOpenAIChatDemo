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
    private readonly ILogger<OpenAIService> _logger;

    /// <summary>
    /// Creates a new <see cref="OpenAIService"/>.
    /// </summary>
    public OpenAIService(
        AzureOpenAIClient azureOpenAIClient,
        IOptions<AzureOpenAIOptions> options,
        ILogger<OpenAIService> logger)
    {
        ArgumentNullException.ThrowIfNull(azureOpenAIClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options.Value;
        _logger = logger;
        _chatClient = azureOpenAIClient.GetChatClient(_options.DeploymentName);
    }

    /// <inheritdoc />
    public async Task<ChatResponse> GetChatCompletionAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var messages = BuildMessages(request, systemPrompt: _options.SystemPrompt);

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

            return new ChatResponse { Answer = answer };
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
    public async IAsyncEnumerable<string> StreamChatCompletionAsync(
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var messages = BuildMessages(request, systemPrompt: _options.SystemPrompt);

        _logger.LogInformation(
            "Starting streaming chat completion for deployment '{Deployment}'.",
            _options.DeploymentName);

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

    private static List<ChatMessage> BuildMessages(ChatRequest request, string systemPrompt)
    {
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(systemPrompt)
        };

        if (request.History is { Count: > 0 })
        {
            foreach (var turn in request.History)
            {
                messages.Add(turn.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase)
                    ? new AssistantChatMessage(turn.Content)
                    : new UserChatMessage(turn.Content));
            }
        }

        messages.Add(new UserChatMessage(request.Message));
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
