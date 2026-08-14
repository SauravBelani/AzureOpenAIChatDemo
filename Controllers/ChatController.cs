using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AzureOpenAIChatDemo.Models;
using AzureOpenAIChatDemo.Services;
using Microsoft.AspNetCore.Mvc;

namespace AzureOpenAIChatDemo.Controllers;

/// <summary>
/// Chat Completions API backed by Azure OpenAI.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class ChatController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonNullIgnored = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IOpenAIService _openAIService;
    private readonly ILogger<ChatController> _logger;

    /// <summary>
    /// Creates a new <see cref="ChatController"/>.
    /// </summary>
    public ChatController(IOpenAIService openAIService, ILogger<ChatController> logger)
    {
        _openAIService = openAIService;
        _logger = logger;
    }

    /// <summary>
    /// Sends a message to Azure OpenAI and returns the full assistant response.
    /// </summary>
    /// <param name="request">The chat request containing the user message and optional history.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The assistant's answer.</returns>
    /// <response code="200">Chat completion succeeded.</response>
    /// <response code="400">The request is invalid.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost]
    [ProducesResponseType(typeof(ChatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ChatResponse>> ChatAsync(
        [FromBody] ChatRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        _logger.LogDebug("Processing chat request. Message length: {Length}.", request.Message.Length);

        ChatResponse response = await _openAIService
            .GetChatCompletionAsync(request, cancellationToken)
            .ConfigureAwait(false);

        return Ok(response);
    }

    /// <summary>
    /// Streams an Azure OpenAI chat completion using Server-Sent Events (SSE).
    /// </summary>
    /// <remarks>
    /// Each event is a JSON object: <c>{"content":"..."}</c>.
    /// A final event <c>{"done":true}</c> signals completion.
    /// When history was compacted, that event also includes
    /// <c>conversationSummary</c> and <c>retainedHistoryCount</c>.
    /// </remarks>
    /// <param name="request">The chat request containing the user message and optional history.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">SSE stream of assistant tokens.</response>
    /// <response code="400">The request is invalid.</response>
    [HttpPost("stream")]
    [Produces("text/event-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task StreamAsync(
        [FromBody] ChatRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryValidateModel(request, out var validationErrors))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            Response.ContentType = "application/json";
            await Response.WriteAsJsonAsync(new ValidationProblemDetails(validationErrors), cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        _logger.LogDebug("Processing streaming chat request.");

        Response.Headers.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";

        ChatStreamResult stream = await _openAIService
            .StreamChatCompletionAsync(request, cancellationToken)
            .ConfigureAwait(false);

        await foreach (string chunk in stream.Tokens.ConfigureAwait(false))
        {
            var payload = JsonSerializer.Serialize(new { content = chunk });
            await WriteSseEventAsync(payload, cancellationToken).ConfigureAwait(false);
            await Response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        var donePayload = JsonSerializer.Serialize(new
        {
            done = true,
            conversationSummary = stream.ConversationSummary,
            retainedHistoryCount = stream.RetainedHistoryCount
        }, JsonNullIgnored);

        await WriteSseEventAsync(donePayload, cancellationToken).ConfigureAwait(false);
        await Response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task WriteSseEventAsync(string data, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes($"data: {data}\n\n");
        await Response.Body.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }

    private static bool TryValidateModel(
        ChatRequest request,
        out Dictionary<string, string[]> errors)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(request);
        var isValid = Validator.TryValidateObject(request, context, results, validateAllProperties: true);

        if (request.History is not null)
        {
            for (var i = 0; i < request.History.Count; i++)
            {
                var turnContext = new ValidationContext(request.History[i]);
                var turnResults = new List<ValidationResult>();
                if (!Validator.TryValidateObject(request.History[i], turnContext, turnResults, validateAllProperties: true))
                {
                    isValid = false;
                    foreach (var result in turnResults)
                    {
                        results.Add(new ValidationResult(
                            result.ErrorMessage,
                            result.MemberNames.Select(m => $"History[{i}].{m}")));
                    }
                }
            }
        }

        errors = results
            .GroupBy(r => r.MemberNames.FirstOrDefault() ?? string.Empty)
            .ToDictionary(
                g => g.Key,
                g => g.Select(r => r.ErrorMessage ?? "Invalid value.").ToArray());

        return isValid;
    }
}
