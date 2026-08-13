using System.Net;
using System.Text.Json;
using AzureOpenAIChatDemo.Models;

namespace AzureOpenAIChatDemo.Middleware;

/// <summary>
/// Catches unhandled exceptions and returns a consistent JSON error payload.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    /// <summary>
    /// Creates a new <see cref="ExceptionHandlingMiddleware"/>.
    /// </summary>
    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    /// <summary>
    /// Invokes the middleware pipeline.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request was cancelled by the client. TraceId: {TraceId}", context.TraceIdentifier);
            // 499 is the conventional "Client Closed Request" status (not an official ASP.NET constant).
            context.Response.StatusCode = 499;
        }
        catch (Exception ex)
        {
            await WriteErrorAsync(context, ex).ConfigureAwait(false);
        }
    }

    private async Task WriteErrorAsync(HttpContext context, Exception exception)
    {
        var (status, title, detail) = MapException(exception);

        _logger.LogError(
            exception,
            "Unhandled exception. Status: {Status}. TraceId: {TraceId}.",
            status,
            context.TraceIdentifier);

        if (context.Response.HasStarted)
        {
            _logger.LogWarning("Response has already started; cannot write error payload.");
            throw exception;
        }

        context.Response.Clear();
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = status;

        var payload = new ErrorResponse
        {
            Status = status,
            Title = title,
            Detail = _environment.IsDevelopment()
                ? detail
                : "An unexpected error occurred. Please try again later.",
            TraceId = context.TraceIdentifier
        };

        await context.Response
            .WriteAsync(JsonSerializer.Serialize(payload, JsonOptions))
            .ConfigureAwait(false);
    }

    private static (int Status, string Title, string Detail) MapException(Exception exception) =>
        exception switch
        {
            ArgumentException argEx => (
                StatusCodes.Status400BadRequest,
                "Bad Request",
                argEx.Message),

            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "Authentication failed for Azure OpenAI."),

            HttpRequestException httpEx => (
                StatusCodes.Status502BadGateway,
                "Bad Gateway",
                httpEx.Message),

            TimeoutException timeoutEx => (
                StatusCodes.Status504GatewayTimeout,
                "Gateway Timeout",
                timeoutEx.Message),

            System.ClientModel.ClientResultException clientEx when clientEx.Status is >= 400 and < 500 => (
                clientEx.Status == 401 || clientEx.Status == 403
                    ? StatusCodes.Status401Unauthorized
                    : StatusCodes.Status400BadRequest,
                "Azure OpenAI Client Error",
                clientEx.Message),

            System.ClientModel.ClientResultException clientEx => (
                StatusCodes.Status502BadGateway,
                "Azure OpenAI Service Error",
                clientEx.Message),

            _ => (
                (int)HttpStatusCode.InternalServerError,
                "Internal Server Error",
                exception.Message)
        };
}
